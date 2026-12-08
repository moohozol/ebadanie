using Ebadanie.Features.Eval180.Infrastructure;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval180.Languages;

public sealed record LanguageDto(string Code, string Name, bool IsDefault, int DisplayOrder);

public sealed class SaveLanguageRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
    public int DisplayOrder { get; set; } = 1;
}

public sealed class SaveLanguageValidator : AbstractValidator<SaveLanguageRequest>
{
    public SaveLanguageValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("Kod języka jest wymagany.")
            .MaximumLength(5).WithMessage("Kod języka może mieć maksymalnie 5 znaków.")
            .Matches("^[a-zA-Z-]+$").WithMessage("Kod języka może zawierać wyłącznie litery i myślnik.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nazwa języka jest wymagana.")
            .MaximumLength(100).WithMessage("Nazwa języka może mieć maksymalnie 100 znaków.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");
    }
}

public sealed class LanguageService(
    IEval180DbContextFactory dbFactory,
    IValidator<SaveLanguageRequest> validator)
{
    public async Task<IReadOnlyList<LanguageDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.SupportedLanguages
            .AsNoTracking()
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Code)
            .Select(x => new LanguageDto(x.Code, x.Name, x.IsDefault, x.DisplayOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<LanguageDto>> SaveAsync(SaveLanguageRequest request, CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<LanguageDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedCode = request.Code.Trim().ToLowerInvariant();
        var normalizedName = request.Name.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existing = await db.SupportedLanguages
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(x => x.Code == normalizedCode, cancellationToken);

        if (request.IsDefault)
        {
            var others = await db.SupportedLanguages
                .Where(x => x.Code != normalizedCode && x.IsDefault)
                .ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
            }
        }

        if (existing is null)
        {
            var hasDefault = await db.SupportedLanguages.AnyAsync(x => x.IsDefault, cancellationToken);
            existing = new SupportedLanguage
            {
                Code = normalizedCode,
                Name = normalizedName,
                IsDefault = request.IsDefault || !hasDefault,
                DisplayOrder = request.DisplayOrder,
                IsDeleted = false
            };
            db.SupportedLanguages.Add(existing);
        }
        else
        {
            if (existing.IsDefault && !request.IsDefault)
            {
                var anotherDefaultExists = await db.SupportedLanguages
                    .AnyAsync(x => x.Code != normalizedCode && x.IsDefault, cancellationToken);
                if (!anotherDefaultExists)
                {
                    return Result<LanguageDto>.Failure("Musi pozostać co najmniej jeden język domyślny.");
                }
            }

            existing.Name = normalizedName;
            existing.IsDefault = request.IsDefault;
            existing.DisplayOrder = request.DisplayOrder;
            existing.IsDeleted = false;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<LanguageDto>.Success(new LanguageDto(existing.Code, existing.Name, existing.IsDefault, existing.DisplayOrder));
    }

    public async Task<Result<bool>> DeleteAsync(string code, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return Result<bool>.Failure("Kod języka jest wymagany.");
        }

        var normalizedCode = code.Trim().ToLowerInvariant();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.SupportedLanguages.FirstOrDefaultAsync(x => x.Code == normalizedCode, cancellationToken);
        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono wskazanego języka.");
        }

        if (entity.IsDefault)
        {
            return Result<bool>.Failure("Nie można usunąć języka domyślnego.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}
