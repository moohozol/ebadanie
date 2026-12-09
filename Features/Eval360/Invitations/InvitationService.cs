#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Invitations;

public sealed record EvaluatorInvitationDto(
    Guid Id,
    Guid AccessCode,
    string EvaluatorName,
    string? EvaluatorEmail,
    int SurveyCount,
    int CompletedCount,
    DateTimeOffset? LastSentUtc,
    int SentCount);

public sealed record EvaluatorSurveyItemDto(
    Guid AssignmentId,
    string AssessedFullName,
    string? Department,
    string? Position,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    Eval360SurveyStatus Status);

public sealed record EvaluatorPortalDto(
    Guid AccessCode,
    string EvaluatorName,
    string? EvaluatorEmail,
    IReadOnlyList<EvaluatorSurveyItemDto> Surveys);

public sealed record InvitationEmailContent(
    string Recipient,
    string Subject,
    string PortalUrl,
    string IntroParagraph,
    string InstructionParagraph,
    string ClosingParagraph);

public sealed class InvitationService(IEval360DbContextFactory dbFactory)
{
    public async Task<IReadOnlyList<EvaluatorInvitationDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var activeEvaluators = await db.ParticipantEvaluators
            .Where(e => !e.AssessedParticipant.IsDeleted)
            .ToListAsync(cancellationToken);

        var existingInvitations = await db.EvaluatorInvitations.ToListAsync(cancellationToken);

        var invitationByKey = existingInvitations.ToDictionary(
            i => BuildIdentityKey(i.EvaluatorEmail, i.EvaluatorName),
            StringComparer.OrdinalIgnoreCase);

        var grouped = activeEvaluators
            .GroupBy(e => BuildIdentityKey(e.EvaluatorEmail, e.EvaluatorName), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dirty = false;
        foreach (var group in grouped)
        {
            var sample = group.First();
            if (!invitationByKey.TryGetValue(group.Key, out var invitation))
            {
                invitation = new EvaluatorInvitation
                {
                    Id = Guid.NewGuid(),
                    AccessCode = Guid.NewGuid(),
                    EvaluatorName = sample.EvaluatorName,
                    EvaluatorEmail = sample.EvaluatorEmail
                };
                db.EvaluatorInvitations.Add(invitation);
                invitationByKey[group.Key] = invitation;
                dirty = true;
            }
            else if (!string.Equals(invitation.EvaluatorName, sample.EvaluatorName, StringComparison.Ordinal))
            {
                invitation.EvaluatorName = sample.EvaluatorName;
                dirty = true;
            }
        }

        if (dirty)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return grouped
            .Select(group =>
            {
                var invitation = invitationByKey[group.Key];
                return new EvaluatorInvitationDto(
                    invitation.Id,
                    invitation.AccessCode,
                    invitation.EvaluatorName,
                    invitation.EvaluatorEmail,
                    group.Count(),
                    group.Count(x => x.Status == Eval360SurveyStatus.Completed),
                    invitation.LastSentUtc,
                    invitation.SentCount);
            })
            .OrderBy(x => x.EvaluatorName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<EvaluatorInvitationDto>> MarkSentAsync(
        Guid invitationId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var invitation = await db.EvaluatorInvitations
            .FirstOrDefaultAsync(x => x.Id == invitationId, cancellationToken);

        if (invitation is null)
        {
            return Result<EvaluatorInvitationDto>.Failure("Nie znaleziono zaproszenia.");
        }

        invitation.LastSentUtc = DateTimeOffset.UtcNow;
        invitation.SentCount += 1;
        await db.SaveChangesAsync(cancellationToken);

        var key = BuildIdentityKey(invitation.EvaluatorEmail, invitation.EvaluatorName);
        var assignments = (await db.ParticipantEvaluators
                .AsNoTracking()
                .Where(e => !e.AssessedParticipant.IsDeleted)
                .ToListAsync(cancellationToken))
            .Where(e => string.Equals(BuildIdentityKey(e.EvaluatorEmail, e.EvaluatorName), key, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return Result<EvaluatorInvitationDto>.Success(new EvaluatorInvitationDto(
            invitation.Id,
            invitation.AccessCode,
            invitation.EvaluatorName,
            invitation.EvaluatorEmail,
            assignments.Count,
            assignments.Count(x => x.Status == Eval360SurveyStatus.Completed),
            invitation.LastSentUtc,
            invitation.SentCount));
    }

    public async Task<EvaluatorPortalDto?> GetPortalAsync(
        Guid accessCode,
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        if (accessCode == Guid.Empty)
        {
            return null;
        }

        var normalizedLanguage = string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        // Ensure invitations are synced before lookup in case participant data changed
        var invitation = await db.EvaluatorInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccessCode == accessCode, cancellationToken);

        if (invitation is null)
        {
            return null;
        }

        var key = BuildIdentityKey(invitation.EvaluatorEmail, invitation.EvaluatorName);

        var assignments = (await db.ParticipantEvaluators
                .AsNoTracking()
                .Include(e => e.AssessedParticipant)
                .Include(e => e.Relation)
                    .ThenInclude(r => r.Translations)
                .Where(e => !e.AssessedParticipant.IsDeleted)
                .OrderBy(e => e.AssessedParticipant.DisplayOrder)
                .ThenBy(e => e.DisplayOrder)
                .ToListAsync(cancellationToken))
            .Where(e => string.Equals(BuildIdentityKey(e.EvaluatorEmail, e.EvaluatorName), key, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var surveys = assignments.Select(a =>
        {
            var preferredRelation = a.Relation.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage)
                ?? a.Relation.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
                ?? a.Relation.Translations.FirstOrDefault();

            return new EvaluatorSurveyItemDto(
                a.Id,
                a.AssessedParticipant.FullName,
                a.AssessedParticipant.Department,
                a.AssessedParticipant.Position,
                preferredRelation?.Name ?? string.Empty,
                a.Relation.IsBoss,
                a.Relation.IsSelfEsteem,
                a.Status);
        }).ToList();

        return new EvaluatorPortalDto(
            invitation.AccessCode,
            invitation.EvaluatorName,
            invitation.EvaluatorEmail,
            surveys);
    }

    public static InvitationEmailContent BuildEmailPreview(EvaluatorInvitationDto invitation, string baseUri)
    {
        var normalizedBase = baseUri.TrimEnd('/');
        var portalUrl = $"{normalizedBase}/eval360/surveys/{invitation.AccessCode}";
        var recipient = string.IsNullOrWhiteSpace(invitation.EvaluatorEmail)
            ? $"{invitation.EvaluatorName} (brak adresu e-mail — wersja papierowa)"
            : $"{invitation.EvaluatorName} <{invitation.EvaluatorEmail}>";

        var surveyWord = invitation.SurveyCount == 1 ? "ankietę" : invitation.SurveyCount < 5 ? "ankiety" : "ankiet";

        return new InvitationEmailContent(
            Recipient: recipient,
            Subject: "Zaproszenie do udziału w ocenie kompetencji i zachowań (180/270/360)",
            PortalUrl: portalUrl,
            IntroParagraph: $"Dzień dobry {invitation.EvaluatorName}, zapraszamy do udziału w badaniu kompetencji i zachowań pracowników. Masz przypisaną liczbę arkuszy do wypełnienia: {invitation.SurveyCount} ({surveyWord}).",
            InstructionParagraph: "Kliknij poniższy link, aby otworzyć swój indywidualny zbiór ankiet wraz z aktualnym statusem realizacji. Link jest przypisany wyłącznie do Ciebie:",
            ClosingParagraph: "Dziękujemy za rzetelną informację zwrotną wspierającą rozwój zespołu i organizacji.");
    }

    private static string BuildIdentityKey(string? email, string name) =>
        !string.IsNullOrWhiteSpace(email)
            ? $"email:{email.Trim().ToLowerInvariant()}"
            : $"name:{name.Trim().ToLowerInvariant()}";
}

