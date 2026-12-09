#nullable enable

using Ebadanie.Features.Eval360.Infrastructure;
using Ebadanie.Models;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Ebadanie.Features.Eval360.Departments;

public sealed record DepartmentListItemDto(
    Guid Id,
    int DisplayOrder,
    string Name,
    int CompetencyCount);

public sealed class SaveDepartmentRequest
{
    public Guid? Id { get; set; }
    public int DisplayOrder { get; set; } = 1;
    public string Name { get; set; } = string.Empty;
}

public sealed class SaveDepartmentValidator : AbstractValidator<SaveDepartmentRequest>
{
    public SaveDepartmentValidator()
    {
        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0).WithMessage("Kolejność nie może być ujemna.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nazwa działu jest wymagana.")
            .MaximumLength(150).WithMessage("Nazwa działu może mieć maksymalnie 150 znaków.");
    }
}

public sealed class DepartmentService(
    IEval360DbContextFactory dbFactory,
    IValidator<SaveDepartmentRequest> validator)
{
    public async Task<IReadOnlyList<DepartmentListItemDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var departments = await db.Departments
            .AsNoTracking()
            .Include(d => d.CompetencyDepartments)
                .ThenInclude(cd => cd.Competency)
            .OrderBy(d => d.DisplayOrder)
            .ToListAsync(cancellationToken);

        return departments
            .Select(d => new DepartmentListItemDto(
                d.Id,
                d.DisplayOrder,
                d.Name,
                d.CompetencyDepartments.Count(cd => cd.Competency is not null && !cd.Competency.IsDeleted)))
            .OrderBy(d => d.DisplayOrder)
            .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public async Task<Result<DepartmentListItemDto>> SaveAsync(
        SaveDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<DepartmentListItemDto>.Failure(validation.Errors[0].ErrorMessage);
        }

        var normalizedName = request.Name.Trim();

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var existingNames = await db.Departments
            .Where(d => !request.Id.HasValue || d.Id != request.Id.Value)
            .Select(d => d.Name)
            .ToListAsync(cancellationToken);

        if (existingNames.Any(name => string.Equals(name, normalizedName, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<DepartmentListItemDto>.Failure($"Dział „{normalizedName}” już istnieje.");
        }

        Department? entity = null;
        if (request.Id.HasValue && request.Id.Value != Guid.Empty)
        {
            entity = await db.Departments
                .Include(d => d.CompetencyDepartments)
                .FirstOrDefaultAsync(d => d.Id == request.Id.Value, cancellationToken);
        }

        if (entity is null)
        {
            entity = new Department
            {
                Id = request.Id is { } id && id != Guid.Empty ? id : Guid.NewGuid(),
                DisplayOrder = request.DisplayOrder,
                Name = normalizedName
            };
            db.Departments.Add(entity);
        }
        else
        {
            entity.DisplayOrder = request.DisplayOrder;
            entity.Name = normalizedName;
        }

        await db.SaveChangesAsync(cancellationToken);
        return Result<DepartmentListItemDto>.Success(new DepartmentListItemDto(
            entity.Id,
            entity.DisplayOrder,
            entity.Name,
            entity.CompetencyDepartments.Count));
    }

    public async Task<Result<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Departments
            .Include(d => d.CompetencyDepartments)
            .FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

        if (entity is null)
        {
            return Result<bool>.Failure("Nie znaleziono działu.");
        }

        if (entity.CompetencyDepartments.Count > 0)
        {
            return Result<bool>.Failure(
                "Nie można usunąć działu przypisanego do kompetencji. Najpierw usuń przypisania w katalogu kompetencji.");
        }

        entity.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);
        return Result<bool>.Success(true);
    }
}

