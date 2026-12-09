#nullable enable

using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.RatingLevels;

public sealed record RatingLevelKindOption(RatingLevelKind Kind, string Label, string Description);

public static class RatingLevelKinds
{
    public static IReadOnlyList<RatingLevelKindOption> All { get; } =
    [
        new(RatingLevelKind.Standard, "Standardowa ocena", "Pozycja wliczana do wyników i średnich w raportach."),
        new(RatingLevelKind.Refusal, "Odmowa odpowiedzi", "Osoba oceniająca odmówiła odpowiedzi (wyłączone ze średnich)."),
        new(RatingLevelKind.UnableToObserve, "Brak możliwości obserwacji", "Brak wystarczających obserwacji do oceny (wyłączone ze średnich).")
    ];

    public static IReadOnlyDictionary<RatingLevelKind, string> Labels { get; } =
        All.ToDictionary(x => x.Kind, x => x.Label);

    public static string GetLabel(RatingLevelKind kind) =>
        Labels.TryGetValue(kind, out var label) ? label : Labels[RatingLevelKind.Standard];
}

public sealed record RatingLevelTranslationDto(string LanguageCode, string Label, string? Description);

public sealed record RatingLevelDto(
    Guid Id,
    int Value,
    int DisplayOrder,
    RatingLevelKind Kind,
    string Label,
    string? Description,
    IReadOnlyList<RatingLevelTranslationDto> Translations);

public sealed class SaveRatingLevelRequest
{
    public Guid? Id { get; set; }
    public int Value { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public RatingLevelKind Kind { get; set; } = RatingLevelKind.Standard;
    public string LanguageCode { get; set; } = "pl";
    public string Label { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public sealed class SaveRatingLevelValidator : AbstractValidator<SaveRatingLevelRequest>
{
    public SaveRatingLevelValidator()
    {
        RuleFor(x => x.Value)
            .GreaterThanOrEqualTo(0).WithMessage("Wartość poziomu oceny nie może być ujemna.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.Kind)
            .IsInEnum().WithMessage("Nieprawidłowy typ poziomu skali.");

        RuleFor(x => x.LanguageCode)
            .NotEmpty().WithMessage("Kod języka jest wymagany.")
            .Must(Eval180Languages.IsSupported).WithMessage("Obsługiwane są wyłącznie języki aplikacji: pl, en, uk.");

        RuleFor(x => x.Label)
            .NotEmpty().WithMessage("Etykieta poziomu oceny jest wymagana.")
            .MaximumLength(100).WithMessage("Etykieta poziomu oceny może mieć maksymalnie 100 znaków.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Opis poziomu oceny może mieć maksymalnie 500 znaków.");
    }
}

public sealed class RatingLevelService(
    IEval180DbContextFactory dbFactory,
    IValidator<SaveRatingLevelRequest> validator)
{
    public async Task<IReadOnlyList<RatingLevelDto>> GetAllAsync(
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var normalizedLanguage = string.IsNullOrWhiteSpace(languageCode)
            ? "pl"
            : languageCode.Trim().ToLowerInvariant();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var levels = await db.RatingLevels
            .AsNoTracking()
            .Include(x => x.Translations)
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Value)
            .ToListAsync(cancellationToken);

        return levels.Select(level =>
        {
            var preferred = level.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage)
                ?? level.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
                ?? level.Translations.FirstOrDefault();

            return new RatingLevelDto(
                level.Id,
                level.Value,
                level.DisplayOrder,
                level.Kind,
                preferred?.Label ?? level.Value.ToString(),
                preferred?.Description,
                level.Translations
                    .OrderBy(t => t.LanguageCode)
                    .Select(t => new RatingLevelTranslationDto(t.LanguageCode, t.Label, t.Description))
                    .ToList());
        }).ToList();
    }

    public async Task<Result<RatingLevelDto>> SaveAsync(
        SaveRatingLevelRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<RatingLevelDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = request.LanguageCode.Trim().ToLowerInvariant();
        var normalizedLabel = request.Label.Trim();
        var normalizedDescription = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var duplicateValue = await db.RatingLevels
            .AnyAsync(x => x.Value == request.Value && (!request.Id.HasValue || x.Id != request.Id.Value), cancellationToken);
        if (duplicateValue)
        {
            return Result<RatingLevelDto>.Failure($"Poziom o wartości {request.Value} już istnieje.");
        }

        if (request.Kind != RatingLevelKind.Standard)
        {
            var duplicateKind = await db.RatingLevels.AnyAsync(
                x => x.Kind == request.Kind && (!request.Id.HasValue || x.Id != request.Id.Value),
                cancellationToken);
            if (duplicateKind)
            {
                return Result<RatingLevelDto>.Failure(
                    $"Poziom typu „{RatingLevelKinds.GetLabel(request.Kind)}” jest już przypisany do innej pozycji skali.");
            }
        }

        RatingLevel? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.RatingLevels
                .Include(x => x.Translations)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = new RatingLevel
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                Value = request.Value,
                DisplayOrder = request.DisplayOrder,
                Kind = request.Kind,
                Translations =
                [
                    new RatingLevelTranslation
                    {
                        LanguageCode = normalizedLanguage,
                        Label = normalizedLabel,
                        Description = normalizedDescription
                    }
                ]
            };
            db.RatingLevels.Add(entity);
        }
        else
        {
            entity.Value = request.Value;
            entity.DisplayOrder = request.DisplayOrder;
            entity.Kind = request.Kind;

            var translation = entity.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage);
            if (translation is null)
            {
                entity.Translations.Add(new RatingLevelTranslation
                {
                    RatingLevelId = entity.Id,
                    LanguageCode = normalizedLanguage,
                    Label = normalizedLabel,
                    Description = normalizedDescription
                });
            }
            else
            {
                translation.Label = normalizedLabel;
                translation.Description = normalizedDescription;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return Result<RatingLevelDto>.Success(new RatingLevelDto(
            entity.Id,
            entity.Value,
            entity.DisplayOrder,
            entity.Kind,
            normalizedLabel,
            normalizedDescription,
            entity.Translations
                .OrderBy(t => t.LanguageCode)
                .Select(t => new RatingLevelTranslationDto(t.LanguageCode, t.Label, t.Description))
                .ToList()));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return Result<bool>.Failure("Nieprawidłowy identyfikator poziomu oceny.");
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.RatingLevels.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono wskazanego poziomu oceny.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
