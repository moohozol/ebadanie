#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Participants;

public sealed record ParticipantEvaluatorDto(
    Guid Id,
    Guid AssessedParticipantId,
    Guid RelationId,
    string RelationName,
    bool IsBoss,
    bool IsSelfEsteem,
    int DisplayOrder,
    string EvaluatorName,
    string? EvaluatorEmail);

public sealed record AssessedParticipantDto(
    Guid Id,
    int DisplayOrder,
    string FullName,
    string? Email,
    string? Department,
    string? Position,
    IReadOnlyList<ParticipantEvaluatorDto> Evaluators);

public sealed class SaveAssessedParticipantRequest
{
    public Guid? Id { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Department { get; set; }
    public string? Position { get; set; }
}

public sealed class SaveParticipantEvaluatorRequest
{
    public Guid? Id { get; set; }
    public Guid AssessedParticipantId { get; set; }
    public Guid RelationId { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public string EvaluatorName { get; set; } = string.Empty;
    public string? EvaluatorEmail { get; set; }
}

public sealed class SaveAssessedParticipantValidator : AbstractValidator<SaveAssessedParticipantRequest>
{
    public SaveAssessedParticipantValidator()
    {
        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Imię i nazwisko osoby ocenianej jest wymagane.")
            .MaximumLength(150).WithMessage("Imię i nazwisko może mieć maksymalnie 150 znaków.");

        RuleFor(x => x.Email)
            .EmailAddress().WithMessage("Podaj prawidłowy adres e-mail osoby ocenianej.")
            .MaximumLength(254).WithMessage("Adres e-mail może mieć maksymalnie 254 znaki.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Department)
            .MaximumLength(150).WithMessage("Nazwa działu może mieć maksymalnie 150 znaków.");

        RuleFor(x => x.Position)
            .MaximumLength(150).WithMessage("Nazwa stanowiska może mieć maksymalnie 150 znaków.");
    }
}

public sealed class SaveParticipantEvaluatorValidator : AbstractValidator<SaveParticipantEvaluatorRequest>
{
    public SaveParticipantEvaluatorValidator()
    {
        RuleFor(x => x.AssessedParticipantId)
            .NotEmpty().WithMessage("Osoba oceniana jest wymagana.");

        RuleFor(x => x.RelationId)
            .NotEmpty().WithMessage("Relacja jest wymagana.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.EvaluatorName)
            .NotEmpty().WithMessage("Imię i nazwisko osoby oceniającej jest wymagane.")
            .MaximumLength(150).WithMessage("Imię i nazwisko oceniającego może mieć maksymalnie 150 znaków.");

        RuleFor(x => x.EvaluatorEmail)
            .EmailAddress().WithMessage("Podaj prawidłowy adres e-mail osoby oceniającej.")
            .MaximumLength(254).WithMessage("Adres e-mail może mieć maksymalnie 254 znaki.")
            .When(x => !string.IsNullOrWhiteSpace(x.EvaluatorEmail));
    }
}

public sealed class ParticipantService(
    IEval360DbContextFactory dbFactory,
    IValidator<SaveAssessedParticipantRequest> participantValidator,
    IValidator<SaveParticipantEvaluatorRequest> evaluatorValidator)
{
    public async Task<IReadOnlyList<AssessedParticipantDto>> GetAllAsync(
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var normalizedLanguage = NormalizeLanguage(languageCode);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var participants = await db.AssessedParticipants
            .AsNoTracking()
            .Include(x => x.Evaluators)
                .ThenInclude(e => e.Relation)
                    .ThenInclude(r => r.Translations)
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync(cancellationToken);

        return participants
            .Select(p => ToParticipantDto(p, normalizedLanguage))
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<AssessedParticipantDto>> SaveParticipantAsync(
        SaveAssessedParticipantRequest request,
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var validation = await participantValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<AssessedParticipantDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = NormalizeLanguage(languageCode);
        var normalizedName = request.FullName.Trim();
        var normalizedEmail = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
        var normalizedDepartment = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        var normalizedPosition = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        if (normalizedEmail is not null)
        {
            var duplicateEmail = await db.AssessedParticipants.AnyAsync(
                x => x.Email == normalizedEmail && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken);
            if (duplicateEmail)
            {
                return Result<AssessedParticipantDto>.Failure($"Osoba oceniana z adresem e-mail „{normalizedEmail}” już istnieje.");
            }
        }

        AssessedParticipant? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.AssessedParticipants
                .Include(x => x.Evaluators)
                    .ThenInclude(e => e.Relation)
                        .ThenInclude(r => r.Translations)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = new AssessedParticipant
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                DisplayOrder = request.DisplayOrder,
                FullName = normalizedName,
                Email = normalizedEmail,
                Department = normalizedDepartment,
                Position = normalizedPosition
            };
            db.AssessedParticipants.Add(entity);
        }
        else
        {
            entity.DisplayOrder = request.DisplayOrder;
            entity.FullName = normalizedName;
            entity.Email = normalizedEmail;
            entity.Department = normalizedDepartment;
            entity.Position = normalizedPosition;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<AssessedParticipantDto>.Success(ToParticipantDto(entity, normalizedLanguage));
    }

    public async Task<Result<bool>> DeleteParticipantAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.AssessedParticipants
            .Include(x => x.Evaluators)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono osoby ocenianej.");
        }

        if (entity.Evaluators.Count > 0)
        {
            return Result<bool>.Failure("Przed usunięciem osoby ocenianej usuń przypisanych oceniających.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    public async Task<Result<ParticipantEvaluatorDto>> SaveEvaluatorAsync(
        SaveParticipantEvaluatorRequest request,
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var validation = await evaluatorValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<ParticipantEvaluatorDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = NormalizeLanguage(languageCode);
        var normalizedName = request.EvaluatorName.Trim();
        var normalizedEmail = string.IsNullOrWhiteSpace(request.EvaluatorEmail) ? null : request.EvaluatorEmail.Trim().ToLowerInvariant();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var participantExists = await db.AssessedParticipants.AnyAsync(x => x.Id == request.AssessedParticipantId, cancellationToken);
        if (!participantExists)
        {
            return Result<ParticipantEvaluatorDto>.Failure("Nie znaleziono osoby ocenianej.");
        }

        var relation = await db.Relations
            .Include(x => x.Translations)
            .FirstOrDefaultAsync(x => x.Id == request.RelationId, cancellationToken);
        if (relation is null)
        {
            return Result<ParticipantEvaluatorDto>.Failure("Nie znaleziono wskazanej relacji.");
        }

        var duplicateAssignment = normalizedEmail is not null
            ? await db.ParticipantEvaluators.AnyAsync(
                x => x.AssessedParticipantId == request.AssessedParticipantId
                    && x.RelationId == request.RelationId
                    && x.EvaluatorEmail == normalizedEmail
                    && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken)
            : (await db.ParticipantEvaluators
                .Where(x => x.AssessedParticipantId == request.AssessedParticipantId
                    && x.RelationId == request.RelationId
                    && x.EvaluatorEmail == null
                    && (!request.Id.HasValue || x.Id != request.Id.Value))
                .Select(x => x.EvaluatorName)
                .ToListAsync(cancellationToken))
                .Any(name => string.Equals(name, normalizedName, StringComparison.OrdinalIgnoreCase));
        if (duplicateAssignment)
        {
            return Result<ParticipantEvaluatorDto>.Failure("Ten oceniający w tej relacji jest już przypisany do wybranej osoby.");
        }

        if (relation.IsSelfEsteem)
        {
            var duplicateSelf = await db.ParticipantEvaluators.AnyAsync(
                x => x.AssessedParticipantId == request.AssessedParticipantId
                    && x.Relation.IsSelfEsteem
                    && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken);
            if (duplicateSelf)
            {
                return Result<ParticipantEvaluatorDto>.Failure("Osoba oceniana może mieć przypisaną tylko jedną samoocenę.");
            }
        }

        ParticipantEvaluator? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.ParticipantEvaluators
                .FirstOrDefaultAsync(
                    x => x.Id == request.Id.Value && x.AssessedParticipantId == request.AssessedParticipantId,
                    cancellationToken);
        }

        if (entity is null)
        {
            entity = new ParticipantEvaluator
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                AssessedParticipantId = request.AssessedParticipantId,
                RelationId = relation.Id,
                DisplayOrder = request.DisplayOrder,
                EvaluatorName = normalizedName,
                EvaluatorEmail = normalizedEmail,
                Relation = relation
            };
            db.ParticipantEvaluators.Add(entity);
        }
        else
        {
            entity.RelationId = relation.Id;
            entity.DisplayOrder = request.DisplayOrder;
            entity.EvaluatorName = normalizedName;
            entity.EvaluatorEmail = normalizedEmail;
            entity.Relation = relation;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<ParticipantEvaluatorDto>.Success(ToEvaluatorDto(entity, normalizedLanguage));
    }

    public async Task<Result<bool>> DeleteEvaluatorAsync(
        Guid assessedParticipantId,
        Guid evaluatorId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ParticipantEvaluators.FirstOrDefaultAsync(
            x => x.Id == evaluatorId && x.AssessedParticipantId == assessedParticipantId,
            cancellationToken);

        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono przypisania oceniającego.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    private static string NormalizeLanguage(string? languageCode) =>
        string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

    private static AssessedParticipantDto ToParticipantDto(AssessedParticipant entity, string languageCode)
    {
        var evaluators = entity.Evaluators
            .Where(e => !e.IsDeleted)
            .OrderBy(e => e.DisplayOrder)
            .Select(e => ToEvaluatorDto(e, languageCode))
            .ToList();

        return new AssessedParticipantDto(
            entity.Id,
            entity.DisplayOrder,
            entity.FullName,
            entity.Email,
            entity.Department,
            entity.Position,
            evaluators);
    }

    private static ParticipantEvaluatorDto ToEvaluatorDto(ParticipantEvaluator entity, string languageCode)
    {
        var preferred = entity.Relation?.Translations.FirstOrDefault(t => t.LanguageCode == languageCode)
            ?? entity.Relation?.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
            ?? entity.Relation?.Translations.FirstOrDefault();

        return new ParticipantEvaluatorDto(
            entity.Id,
            entity.AssessedParticipantId,
            entity.RelationId,
            preferred?.Name ?? string.Empty,
            entity.Relation?.IsBoss ?? false,
            entity.Relation?.IsSelfEsteem ?? false,
            entity.DisplayOrder,
            entity.EvaluatorName,
            entity.EvaluatorEmail);
    }
}

