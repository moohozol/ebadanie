#nullable enable

using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Features.Eval180.Languages;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.Competencies;

public sealed record CompetencyTypeOption(CompetencyType Type, string Label);

public static class CompetencyTypes
{
    public static IReadOnlyList<CompetencyTypeOption> All { get; } =
    [
        new(CompetencyType.Soft, "Kompetencje miękkie"),
        new(CompetencyType.Technical, "Umiejętność techniczna"),
        new(CompetencyType.Other, "Pozostałe kompetencje")
    ];

    public static IReadOnlyDictionary<CompetencyType, string> Labels { get; } =
        All.ToDictionary(x => x.Type, x => x.Label);

    public static string GetLabel(CompetencyType type) =>
        Labels.TryGetValue(type, out var label) ? label : Labels[CompetencyType.Other];
}

public sealed record BehaviorTranslationDto(string LanguageCode, string Description);

public sealed record BehaviorDto(
    Guid Id,
    Guid CompetencyId,
    int DisplayOrder,
    string Description,
    IReadOnlyList<BehaviorTranslationDto> Translations);

public sealed record CompetencyTranslationDto(string LanguageCode, string Name, string? Description);

public sealed record DepartmentDto(Guid Id, string Name, int DisplayOrder);

public sealed record CompetencyDto(
    Guid Id,
    CompetencyType Type,
    int DisplayOrder,
    string Name,
    string? Description,
    IReadOnlyList<CompetencyTranslationDto> Translations,
    IReadOnlyList<BehaviorDto> Behaviors,
    IReadOnlyList<DepartmentDto> Departments);

public sealed class SaveCompetencyRequest
{
    public Guid? Id { get; set; }
    public CompetencyType Type { get; set; } = CompetencyType.Soft;
    public int DisplayOrder { get; set; } = 1;
    public string LanguageCode { get; set; } = "pl";
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public List<Guid> DepartmentIds { get; set; } = [];
}

public sealed class SaveBehaviorRequest
{
    public Guid? Id { get; set; }
    public Guid CompetencyId { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public string LanguageCode { get; set; } = "pl";
    public string Description { get; set; } = string.Empty;
}

public sealed class SaveCompetencyValidator : AbstractValidator<SaveCompetencyRequest>
{
    public SaveCompetencyValidator()
    {
        RuleFor(x => x.Type)
            .IsInEnum().WithMessage("Nieprawidłowy typ kompetencji.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.LanguageCode)
            .NotEmpty().WithMessage("Kod języka jest wymagany.")
            .Must(Eval180Languages.IsSupported).WithMessage("Obsługiwane są wyłącznie języki aplikacji: pl, en, uk.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nazwa kompetencji jest wymagana.")
            .MaximumLength(250).WithMessage("Nazwa kompetencji może mieć maksymalnie 250 znaków.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).WithMessage("Opis kompetencji może mieć maksymalnie 1000 znaków.");
    }
}

public sealed class SaveBehaviorValidator : AbstractValidator<SaveBehaviorRequest>
{
    public SaveBehaviorValidator()
    {
        RuleFor(x => x.CompetencyId)
            .NotEmpty().WithMessage("Kompetencja jest wymagana.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.LanguageCode)
            .NotEmpty().WithMessage("Kod języka jest wymagany.")
            .Must(Eval180Languages.IsSupported).WithMessage("Obsługiwane są wyłącznie języki aplikacji: pl, en, uk.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Opis zachowania jest wymagany.")
            .MaximumLength(1000).WithMessage("Opis zachowania może mieć maksymalnie 1000 znaków.");
    }
}

public sealed class CompetencyService(
    IEval180DbContextFactory dbFactory,
    IValidator<SaveCompetencyRequest> competencyValidator,
    IValidator<SaveBehaviorRequest> behaviorValidator)
{
    public async Task<IReadOnlyList<DepartmentDto>> GetDepartmentsAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Departments
            .AsNoTracking()
            .OrderBy(d => d.DisplayOrder)
            .ThenBy(d => d.Name)
            .Select(d => new DepartmentDto(d.Id, d.Name, d.DisplayOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CompetencyDto>> GetAllAsync(
        string languageCode = "pl",
        CancellationToken cancellationToken = default)
    {
        var normalizedLanguage = NormalizeLanguage(languageCode);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var competencies = await db.Competencies
            .AsNoTracking()
            .Include(x => x.Translations)
            .Include(x => x.Behaviors)
                .ThenInclude(b => b.Translations)
            .Include(x => x.CompetencyDepartments)
                .ThenInclude(cd => cd.Department)
            .OrderBy(x => x.DisplayOrder)
            .ToListAsync(cancellationToken);

        return competencies
            .Select(c => ToCompetencyDto(c, normalizedLanguage))
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<CompetencyDto>> SaveCompetencyAsync(
        SaveCompetencyRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await competencyValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<CompetencyDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = NormalizeLanguage(request.LanguageCode);
        var normalizedName = request.Name.Trim();
        var normalizedDescription = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existingNames = await db.CompetencyTranslations
            .Where(t => t.LanguageCode == normalizedLanguage
                && !t.Competency.IsDeleted
                && (!request.Id.HasValue || t.CompetencyId != request.Id.Value))
            .Select(t => t.Name)
            .ToListAsync(cancellationToken);

        if (existingNames.Any(name => string.Equals(name, normalizedName, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<CompetencyDto>.Failure($"Kompetencja „{normalizedName}” już istnieje.");
        }

        var requestedDepartmentIds = (request.DepartmentIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var departments = requestedDepartmentIds.Count == 0
            ? []
            : await db.Departments
                .Where(d => requestedDepartmentIds.Contains(d.Id))
                .ToListAsync(cancellationToken);

        if (departments.Count != requestedDepartmentIds.Count)
        {
            return Result<CompetencyDto>.Failure("Wybrano nieistniejący dział.");
        }

        Competency? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.Competencies
                .Include(x => x.Translations)
                .Include(x => x.Behaviors)
                    .ThenInclude(b => b.Translations)
                .Include(x => x.CompetencyDepartments)
                    .ThenInclude(cd => cd.Department)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = new Competency
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                Type = request.Type,
                DisplayOrder = request.DisplayOrder,
                Translations =
                [
                    new CompetencyTranslation
                    {
                        LanguageCode = normalizedLanguage,
                        Name = normalizedName,
                        Description = normalizedDescription
                    }
                ]
            };
            db.Competencies.Add(entity);
        }
        else
        {
            entity.Type = request.Type;
            entity.DisplayOrder = request.DisplayOrder;

            var translation = entity.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage);
            if (translation is null)
            {
                entity.Translations.Add(new CompetencyTranslation
                {
                    CompetencyId = entity.Id,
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

        entity.CompetencyDepartments.RemoveAll(cd => !requestedDepartmentIds.Contains(cd.DepartmentId));
        var existingDeptIds = entity.CompetencyDepartments.Select(cd => cd.DepartmentId).ToHashSet();
        foreach (var dept in departments)
        {
            if (existingDeptIds.Add(dept.Id))
            {
                entity.CompetencyDepartments.Add(new CompetencyDepartment
                {
                    CompetencyId = entity.Id,
                    DepartmentId = dept.Id,
                    Department = dept
                });
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<CompetencyDto>.Success(ToCompetencyDto(entity, normalizedLanguage));
    }

    public async Task<Result<bool>> DeleteCompetencyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Competencies
            .Include(x => x.Behaviors)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono kompetencji.");
        }

        if (entity.Behaviors.Count > 0)
        {
            return Result<bool>.Failure("Przed usunięciem kompetencji usuń jej zachowania.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    public async Task<Result<BehaviorDto>> SaveBehaviorAsync(
        SaveBehaviorRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await behaviorValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<BehaviorDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedLanguage = NormalizeLanguage(request.LanguageCode);
        var normalizedDescription = request.Description.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var competencyExists = await db.Competencies.AnyAsync(x => x.Id == request.CompetencyId, cancellationToken);
        if (!competencyExists)
        {
            return Result<BehaviorDto>.Failure("Nie znaleziono kompetencji.");
        }

        var existingDescriptions = await db.BehaviorTranslations
            .Where(t => t.LanguageCode == normalizedLanguage
                && t.Behavior.CompetencyId == request.CompetencyId
                && !t.Behavior.IsDeleted
                && (!request.Id.HasValue || t.BehaviorId != request.Id.Value))
            .Select(t => t.Description)
            .ToListAsync(cancellationToken);

        if (existingDescriptions.Any(desc => string.Equals(desc, normalizedDescription, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<BehaviorDto>.Failure("Takie zachowanie jest już przypisane do tej kompetencji.");
        }

        Behavior? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.Behaviors
                .Include(x => x.Translations)
                .FirstOrDefaultAsync(x => x.Id == request.Id.Value && x.CompetencyId == request.CompetencyId, cancellationToken);
        }

        if (entity is null)
        {
            entity = new Behavior
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                CompetencyId = request.CompetencyId,
                DisplayOrder = request.DisplayOrder,
                Translations =
                [
                    new BehaviorTranslation
                    {
                        LanguageCode = normalizedLanguage,
                        Description = normalizedDescription
                    }
                ]
            };
            db.Behaviors.Add(entity);
        }
        else
        {
            entity.DisplayOrder = request.DisplayOrder;

            var translation = entity.Translations.FirstOrDefault(t => t.LanguageCode == normalizedLanguage);
            if (translation is null)
            {
                entity.Translations.Add(new BehaviorTranslation
                {
                    BehaviorId = entity.Id,
                    LanguageCode = normalizedLanguage,
                    Description = normalizedDescription
                });
            }
            else
            {
                translation.Description = normalizedDescription;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<BehaviorDto>.Success(ToBehaviorDto(entity, normalizedLanguage));
    }

    public async Task<Result<bool>> DeleteBehaviorAsync(
        Guid competencyId,
        Guid behaviorId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Behaviors
            .FirstOrDefaultAsync(x => x.Id == behaviorId && x.CompetencyId == competencyId, cancellationToken);

        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono zachowania w tej kompetencji.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }

    private static string NormalizeLanguage(string? languageCode) =>
        string.IsNullOrWhiteSpace(languageCode) ? "pl" : languageCode.Trim().ToLowerInvariant();

    private static CompetencyDto ToCompetencyDto(Competency entity, string languageCode)
    {
        var preferred = entity.Translations.FirstOrDefault(t => t.LanguageCode == languageCode)
            ?? entity.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
            ?? entity.Translations.FirstOrDefault();

        var behaviors = entity.Behaviors
            .Where(b => !b.IsDeleted)
            .OrderBy(b => b.DisplayOrder)
            .Select(b => ToBehaviorDto(b, languageCode))
            .ToList();

        var departments = entity.CompetencyDepartments
            .Where(cd => cd.Department is not null && !cd.Department.IsDeleted)
            .OrderBy(cd => cd.Department.DisplayOrder)
            .ThenBy(cd => cd.Department.Name)
            .Select(cd => new DepartmentDto(cd.Department.Id, cd.Department.Name, cd.Department.DisplayOrder))
            .ToList();

        return new CompetencyDto(
            entity.Id,
            entity.Type,
            entity.DisplayOrder,
            preferred?.Name ?? string.Empty,
            preferred?.Description,
            entity.Translations
                .OrderBy(t => t.LanguageCode)
                .Select(t => new CompetencyTranslationDto(t.LanguageCode, t.Name, t.Description))
                .ToList(),
            behaviors,
            departments);
    }

    private static BehaviorDto ToBehaviorDto(Behavior entity, string languageCode)
    {
        var preferred = entity.Translations.FirstOrDefault(t => t.LanguageCode == languageCode)
            ?? entity.Translations.FirstOrDefault(t => t.LanguageCode == "pl")
            ?? entity.Translations.FirstOrDefault();

        return new BehaviorDto(
            entity.Id,
            entity.CompetencyId,
            entity.DisplayOrder,
            preferred?.Description ?? string.Empty,
            entity.Translations
                .OrderBy(t => t.LanguageCode)
                .Select(t => new BehaviorTranslationDto(t.LanguageCode, t.Description))
                .ToList());
    }
}

