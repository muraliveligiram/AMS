using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Categories;

public sealed record CategoryDto(int Id, string Name, bool IsActive, bool IsInUse);

public class CategoryRequest
{
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
}

public interface ICategoryService
{
    /// <summary>
    /// Categories are a small lookup list, so this returns the full list (not paged).
    /// Inactive categories are only included when <paramref name="includeInactive"/> is true.
    /// </summary>
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeInactive, CancellationToken ct);
    Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken ct);
    Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public sealed class CategoryService(IApplicationDbContext db, IValidator<CategoryRequest> validator) : ICategoryService
{
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool includeInactive, CancellationToken ct) =>
        await db.ExpenseCategories.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.Name)
            .Select(Projection(db))
            .ToListAsync(ct);

    public async Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        await EnsureUniqueAsync(request.Name, null, ct);
        var category = new ExpenseCategory { Name = request.Name.Trim(), IsActive = request.IsActive };
        db.ExpenseCategories.Add(category);
        await db.SaveChangesAsync(ct);
        return await GetAsync(category.Id, ct);
    }

    public async Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var category = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw NotFoundException.For("Category", id);
        await EnsureUniqueAsync(request.Name, id, ct);
        category.Name = request.Name.Trim();
        category.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Soft-deletes an unused category. Categories referenced by expenses must be deactivated instead,
    /// so historical ledgers keep their category names.
    /// </summary>
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var category = await db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw NotFoundException.For("Category", id);
        var inUse = await db.ApartmentExpenses.AnyAsync(e => e.CategoryId == id, ct)
                    || await db.FlatExpenses.AnyAsync(e => e.CategoryId == id, ct);
        if (inUse)
            throw new ConflictException($"'{category.Name}' is used by existing expenses. Deactivate it instead of deleting.");

        db.ExpenseCategories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    private async Task<CategoryDto> GetAsync(int id, CancellationToken ct) =>
        await db.ExpenseCategories.AsNoTracking().Where(c => c.Id == id).Select(Projection(db)).FirstAsync(ct);

    private async Task EnsureUniqueAsync(string name, int? excludeId, CancellationToken ct)
    {
        var trimmed = name.Trim();
        if (await db.ExpenseCategories.AnyAsync(c => c.Name == trimmed && c.Id != excludeId, ct))
            throw new ConflictException($"A category named '{trimmed}' already exists.");
    }

    private static System.Linq.Expressions.Expression<Func<ExpenseCategory, CategoryDto>> Projection(IApplicationDbContext db) => c =>
        new CategoryDto(c.Id, c.Name, c.IsActive,
            db.ApartmentExpenses.Any(e => e.CategoryId == c.Id) || db.FlatExpenses.Any(e => e.CategoryId == c.Id));
}
