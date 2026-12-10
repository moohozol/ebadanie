#nullable enable

using System.Security.Cryptography;
using System.Text;
using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Ebadanie.Features.Eval360.Invitations;

public sealed record EvaluatorInvitationDto(
    Guid Id,
    Guid AccessCode,
    string EvaluatorName,
    string? EvaluatorEmail,
    int SurveyCount,
    int InProgressCount,
    int CompletedCount,
    DateTimeOffset? LastSentUtc,
    int SentCount,
    string RelationSummary = "",
    Guid? ReportParticipantId = null);

public sealed record EvaluatorSurveyItemDto(
    Guid AssignmentId,
    Guid AssessedParticipantId,
    string AssessedFullName,
    string? Department,
    string? Position,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    Eval360SurveyStatus Status,
    int AnsweredCount,
    int TotalCount);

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
            .Include(e => e.Relation)
                .ThenInclude(r => r.Translations)
            .Where(e => !e.AssessedParticipant.IsDeleted)
            .ToListAsync(cancellationToken);

        var envCompletedParticipantIds = activeEvaluators
            .Where(e => !e.Relation.IsSelfEsteem && e.Status == Eval360SurveyStatus.Completed)
            .Select(e => e.AssessedParticipantId)
            .ToHashSet();

        var lang = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (string.IsNullOrWhiteSpace(lang))
        {
            lang = "pl";
        }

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
                    AccessCode = CreateDeterministicAccessCode(group.Key),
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
                var relationNames = group
                    .Select(x =>
                    {
                        var tr = x.Relation.Translations.FirstOrDefault(t => string.Equals(t.LanguageCode, lang, StringComparison.OrdinalIgnoreCase))
                              ?? x.Relation.Translations.FirstOrDefault(t => string.Equals(t.LanguageCode, "pl", StringComparison.OrdinalIgnoreCase))
                              ?? x.Relation.Translations.FirstOrDefault();
                        return tr?.Name;
                    })
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Distinct(StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                var completedSelf = group.FirstOrDefault(x =>
                    x.Relation.IsSelfEsteem
                    && x.Status == Eval360SurveyStatus.Completed
                    && envCompletedParticipantIds.Contains(x.AssessedParticipantId));

                return new EvaluatorInvitationDto(
                    invitation.Id,
                    invitation.AccessCode,
                    invitation.EvaluatorName,
                    invitation.EvaluatorEmail,
                    group.Count(),
                    group.Count(x => x.Status == Eval360SurveyStatus.InProgress),
                    group.Count(x => x.Status == Eval360SurveyStatus.Completed),
                    invitation.LastSentUtc,
                    invitation.SentCount,
                    string.Join(", ", relationNames),
                    completedSelf?.AssessedParticipantId);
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
            assignments.Count(x => x.Status == Eval360SurveyStatus.InProgress),
            assignments.Count(x => x.Status == Eval360SurveyStatus.Completed),
            invitation.LastSentUtc,
            invitation.SentCount));
    }

    public async Task<int> MarkAllPendingSentAsync(CancellationToken cancellationToken = default)
    {
        var allInvitations = await GetAllAsync(cancellationToken);
        var targetIds = allInvitations
            .Where(x => !string.IsNullOrWhiteSpace(x.EvaluatorEmail) && x.CompletedCount < x.SurveyCount)
            .Select(x => x.Id)
            .ToList();

        if (targetIds.Count == 0)
        {
            return 0;
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var invitations = await db.EvaluatorInvitations
            .Where(x => targetIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        foreach (var invitation in invitations)
        {
            invitation.LastSentUtc = now;
            invitation.SentCount += 1;
        }

        await db.SaveChangesAsync(cancellationToken);
        return invitations.Count;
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

        var invitation = await db.EvaluatorInvitations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AccessCode == accessCode, cancellationToken);

        if (invitation is null)
        {
            await GetAllAsync(cancellationToken);
            invitation = await db.EvaluatorInvitations
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.AccessCode == accessCode, cancellationToken);
        }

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
                .Include(e => e.Answers)
                .Where(e => !e.AssessedParticipant.IsDeleted)
                .OrderBy(e => e.AssessedParticipant.DisplayOrder)
                .ThenBy(e => e.DisplayOrder)
                .ToListAsync(cancellationToken))
            .Where(e => string.Equals(BuildIdentityKey(e.EvaluatorEmail, e.EvaluatorName), key, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var competencies = await db.Competencies
            .AsNoTracking()
            .Include(c => c.Behaviors)
            .Include(c => c.CompetencyDepartments)
                .ThenInclude(cd => cd.Department)
            .ToListAsync(cancellationToken);

        var surveys = assignments.Select(a =>
        {
            var preferredRelation = a.Relation.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage)
                ?? a.Relation.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
                ?? a.Relation.Translations.FirstOrDefault();

            var deptName = a.AssessedParticipant.Department?.Trim();
            var matchingCompetencies = string.IsNullOrWhiteSpace(deptName)
                ? competencies
                : competencies
                    .Where(c => c.CompetencyDepartments.Any(cd =>
                        cd.Department is not null
                        && !cd.Department.IsDeleted
                        && string.Equals(cd.Department.Name, deptName, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

            if (matchingCompetencies.Count == 0)
            {
                matchingCompetencies = competencies;
            }

            var totalCount = matchingCompetencies.Sum(c => c.Behaviors.Count(b => !b.IsDeleted));

            return new EvaluatorSurveyItemDto(
                a.Id,
                a.AssessedParticipantId,
                a.AssessedParticipant.FullName,
                a.AssessedParticipant.Department,
                a.AssessedParticipant.Position,
                preferredRelation?.Name ?? string.Empty,
                a.Relation.IsBoss,
                a.Relation.IsSelfEsteem,
                a.Status,
                a.Answers.Count,
                totalCount);
        }).ToList();

        return new EvaluatorPortalDto(
            invitation.AccessCode,
            invitation.EvaluatorName,
            invitation.EvaluatorEmail,
            surveys);
    }

    public static InvitationEmailContent BuildEmailPreview(EvaluatorInvitationDto invitation, string baseUri) =>
        BuildEmailPreview(invitation, baseUri, localizer: null);

    public static InvitationEmailContent BuildEmailPreview(
        EvaluatorInvitationDto invitation,
        string baseUri,
        IStringLocalizer<LocalizationResource>? localizer)
    {
        var normalizedBase = baseUri.TrimEnd('/');
        var portalUrl = $"{normalizedBase}/eval360/surveys/{invitation.AccessCode}";
        var recipient = string.IsNullOrWhiteSpace(invitation.EvaluatorEmail)
            ? (localizer is not null
                ? string.Format(localizer["Eval360EmailNoEmailTag"], invitation.EvaluatorName)
                : $"{invitation.EvaluatorName} (brak adresu e-mail — wersja papierowa)")
            : $"{invitation.EvaluatorName} <{invitation.EvaluatorEmail}>";

        var surveyWord = localizer is not null
            ? invitation.SurveyCount == 1
                ? localizer["Eval360EmailSurveyWordOne"].Value
                : invitation.SurveyCount < 5
                    ? localizer["Eval360EmailSurveyWordFew"].Value
                    : localizer["Eval360EmailSurveyWordMany"].Value
            : invitation.SurveyCount == 1 ? "ankietę" : invitation.SurveyCount < 5 ? "ankiety" : "ankiet";

        var isReminder = invitation.SentCount > 0 || invitation.LastSentUtc is not null;
        var subject = localizer is not null
            ? (isReminder ? localizer["Eval360EmailSubjectReminder"].Value : localizer["Eval360EmailSubject"].Value)
            : (isReminder
                ? "Przypomnienie: Zaproszenie do udziału w ocenie kompetencji i zachowań (180/270/360)"
                : "Zaproszenie do udziału w ocenie kompetencji i zachowań (180/270/360)");

        var intro = localizer is not null
            ? string.Format(localizer["Eval360EmailIntro"], invitation.EvaluatorName, invitation.SurveyCount, surveyWord)
            : $"Dzień dobry {invitation.EvaluatorName}, zapraszamy do udziału w badaniu kompetencji i zachowań pracowników. Masz przypisaną liczbę arkuszy do wypełnienia: {invitation.SurveyCount} ({surveyWord}).";

        var instruction = localizer is not null
            ? localizer["Eval360EmailInstruction"].Value
            : "Kliknij poniższy link, aby otwzyć swój indywidualny zbiór ankiet wraz z aktualnym statusem realizacji. Link jest przypisany wyłącznie do Ciebie:";

        var closing = localizer is not null
            ? localizer["Eval360EmailClosing"].Value
            : "Dziękujemy za rzetelną informację zwrotną wspierającą rozwój zespołu i organizacji.";

        return new InvitationEmailContent(
            Recipient: recipient,
            Subject: subject,
            PortalUrl: portalUrl,
            IntroParagraph: intro,
            InstructionParagraph: instruction,
            ClosingParagraph: closing);
    }

    private static string BuildIdentityKey(string? email, string name) =>
        !string.IsNullOrWhiteSpace(email)
            ? $"email:{email.Trim().ToLowerInvariant()}"
            : $"name:{name.Trim().ToLowerInvariant()}";

    private static Guid CreateDeterministicAccessCode(string identityKey)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"eval360-access:{identityKey}"));
        return new Guid(hash.AsSpan(0, 16));
    }
}

