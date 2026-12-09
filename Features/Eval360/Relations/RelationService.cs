#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Features.Eval360.Languages;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Relations;

public sealed record RelationTranslationDto(string LanguageCode, string Name, string? Description);

public sealed record RelationDto(
    Guid Id,
    int DisplayOrder,
    bool IsBoss,
    bool IsSelfEsteem,
    string Name,
    string? Description,
    IReadOnlyList<RelationTranslationDto> Translations);

public sealed class SaveRelationRequest
{
    public Guid? Id { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public bool IsBoss { get; set; }
    public bool IsSelfEsteem { get; set; }
    public string LanguageCode { get; set; } = "pl";
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public sealed class SaveRelationValidator : AbstractValidator<SaveRelationRequest>
{
    public SaveRelationValidator()
    {
        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.LanguageCode)
            .NotEmpty().WithMessage("Kod języka jest wymagany.")
            .Must(Eval360Languages.IsSupported).WithMessage("Obsługiwane są wyłącznie języki aplikacji: pl, en, uk.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nazwa relacji jest wymagana.")
            .MaximumLength(100).WithMessage("Nazwa relacji może mieć maksymalnie 100 znaków.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Opis relacji może mieć maksymalnie 500 znaków.");

        RuleFor(x => x)
            .Must(x => !(x.IsBoss && x.IsSelfEsteem))
            .WithMessage("Relacja nie może być jednocześnie oznaczona jako przełożony (IsBoss) oraz samoocena (IsSelfEsteem).");
    }
}

public sealed class RelationService(
    IEval360DbContextFactory dbFactory,
    IValidator<SaveRelationRequest> validator)
{
    public async Task<IReadOnlyList<RelationDto>> GetAllAsync(
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var normalizedLanguage = NormalizeLanguage(languageCode);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var relations = await db.Relations
            .AsNoTracking()
            .Include(x => x.Translations)
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync(cancellationToken);

        return relations
            .Select(r => ToDto(r, normalizedLanguage))
            .OrderBy(r => r.DisplayOrder)
            .ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<RelationDto>> SaveAsync(
        SaveRelationRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<RelationDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = NormalizeLanguage(request.LanguageCode);
        var normalizedName = request.Name.Trim();
        var normalizedDescription = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existingNames = await db.RelationTranslations
            .Where(t => t.LanguageCode == normalizedLanguage
                && !t.Relation.IsDeleted
                && (!request.Id.HasValue || t.RelationId != request.Id.Value))
            .Select(t => t.Name)
            .ToListAsync(cancellationToken);

        if (existingNames.Any(name => string.Equals(name, normalizedName, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<RelationDto>.Failure($"Relacja „{normalizedName}” już istnieje.");
        }

        if (request.IsBoss)
        {
            var duplicateBoss = await db.Relations.AnyAsync(
                x => x.IsBoss && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken);
            if (duplicateBoss)
            {
                return Result<RelationDto>.Failure("Flaga przełożonego (IsBoss) jest już przypisana do innej relacji.");
            }
        }

        if (request.IsSelfEsteem)
        {
            var duplicateSelf = await db.Relations.AnyAsync(
                x => x.IsSelfEsteem && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken);
            if (duplicateSelf)
            {
                return Result<RelationDto>.Failure("Flaga samooceny (IsSelfEsteem) jest już przypisana do innej relacji.");
            }
        }

        Relation? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.Relations
                .Include(x => x.Translations)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = new Relation
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                DisplayOrder = request.DisplayOrder,
                IsBoss = request.IsBoss,
                IsSelfEsteem = request.IsSelfEsteem,
                Translations =
                [
                    new RelationTranslation
                    {
                        LanguageCode = normalizedLanguage,
                        Name = normalizedName,
                        Description = normalizedDescription
                    }
                ]
            };
            db.Relations.Add(entity);
        }
        else
        {
            entity.DisplayOrder = request.DisplayOrder;
            entity.IsBoss = request.IsBoss;
            entity.IsSelfEsteem = request.IsSelfEsteem;

            var translation = entity.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage);
            if (translation is null)
            {
                entity.Translations.Add(new RelationTranslation
                {
                    RelationId = entity.Id,
                    LanguageCode = normalizedLanguage,
                    Name = normalizedName,
                    Description = normalizedDescription
                });
            }
            else
            {
                translation.Name = normalizedName;
                translation.Description = normalizedDescription;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<RelationDto>.Success(ToDto(entity, normalizedLanguage));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Relations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono relacji.");
        }

        if (await db.ParticipantEvaluators.AnyAsync(x => x.RelationId == id, cancellationToken))
        {
            return Result<bool>.Failure("Nie można usunąć relacji przypisanej do uczestników oceny.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    private static string NormalizeLanguage(string? languageCode) =>
        string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

    private static RelationDto ToDto(Relation entity, string languageCode)
    {
        var preferred = entity.Translations.FirstOrDefault(t => t.LanguageCode == languageCode)
            ?? entity.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
            ?? entity.Translations.FirstOrDefault();

        return new RelationDto(
            entity.Id,
            entity.DisplayOrder,
            entity.IsBoss,
            entity.IsSelfEsteem,
            preferred?.Name ?? string.Empty,
            preferred?.Description,
            entity.Translations
                .OrderBy(t => t.LanguageCode)
                .Select(t => new RelationTranslationDto(t.LanguageCode, t.Name, t.Description))
                .ToList());
    }
}

