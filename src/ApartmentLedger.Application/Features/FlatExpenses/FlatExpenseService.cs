using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.FlatExpenses;

public sealed class FlatExpenseRequestValidator : AbstractValidator<FlatExpenseRequest>
{
    public FlatExpenseRequestValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Category is required.");
        RuleFor(x => x.Month).ValidMonth();
        RuleFor(x => x.Year).ValidYear();
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.Description).MaximumLength(500);
    }
}

public interface IFlatExpenseService
{
    Task<MonthlyFlatExpensesDto> GetMonthAsync(int flatId, int? month, int? year, CancellationToken ct);
    Task<ApartmentFlatExpensesDto> GetApartmentMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct);
    Task<FlatExpenseDto> CreateAsync(int flatId, FlatExpenseRequest request, CancellationToken ct);
    Task<FlatExpenseDto> UpdateAsync(int flatId, int id, FlatExpenseRequest request, CancellationToken ct);
    Task DeleteAsync(int flatId, int id, CancellationToken ct);
}

public sealed class FlatExpenseService(IApplicationDbContext db, IValidator<FlatExpenseRequest> validator) : IFlatExpenseService
{
    public async Task<MonthlyFlatExpensesDto> GetMonthAsync(int flatId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var flat = await db.Flats.AsNoTracking().FirstOrDefaultAsync(f => f.Id == flatId, ct)
                   ?? throw NotFoundException.For("Flat", flatId);

        var items = await db.FlatExpenses.AsNoTracking()
            .Where(e => e.FlatId == flatId && e.Month == period.Month && e.Year == period.Year)
            .OrderBy(e => e.Id)
            .Select(Projection)
            .ToListAsync(ct);

        return new MonthlyFlatExpensesDto(flat.Id, flat.FlatNumber, flat.ApartmentId, period.Month, period.Year, items, items.Sum(i => i.Amount));
    }

    public async Task<ApartmentFlatExpensesDto> GetApartmentMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        if (!await db.Apartments.AnyAsync(a => a.Id == apartmentId, ct))
            throw NotFoundException.For("Apartment", apartmentId);

        var items = await db.FlatExpenses.AsNoTracking()
            .Where(e => e.Flat!.ApartmentId == apartmentId && !e.Flat.IsDeleted && e.Month == period.Month && e.Year == period.Year)
            .OrderBy(e => e.Flat!.FlatNumber.Length).ThenBy(e => e.Flat!.FlatNumber).ThenBy(e => e.Id)
            .Select(Projection)
            .ToListAsync(ct);

        return new ApartmentFlatExpensesDto(apartmentId, period.Month, period.Year, items, items.Sum(i => i.Amount));
    }

    public async Task<FlatExpenseDto> CreateAsync(int flatId, FlatExpenseRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        if (!await db.Flats.AnyAsync(f => f.Id == flatId, ct))
            throw NotFoundException.For("Flat", flatId);
        await EnsureActiveCategoryAsync(request.CategoryId, ct);

        var expense = new FlatExpense { FlatId = flatId };
        Apply(expense, request);
        db.FlatExpenses.Add(expense);
        await db.SaveChangesAsync(ct);
        return await GetAsync(expense.Id, ct);
    }

    public async Task<FlatExpenseDto> UpdateAsync(int flatId, int id, FlatExpenseRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var expense = await db.FlatExpenses.FirstOrDefaultAsync(e => e.Id == id && e.FlatId == flatId, ct)
                      ?? throw NotFoundException.For("Flat expense", id);
        if (expense.CategoryId != request.CategoryId)
            await EnsureActiveCategoryAsync(request.CategoryId, ct);

        Apply(expense, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int flatId, int id, CancellationToken ct)
    {
        var expense = await db.FlatExpenses.FirstOrDefaultAsync(e => e.Id == id && e.FlatId == flatId, ct)
                      ?? throw NotFoundException.For("Flat expense", id);
        db.FlatExpenses.Remove(expense);
        await db.SaveChangesAsync(ct);
    }

    private async Task<FlatExpenseDto> GetAsync(int id, CancellationToken ct) =>
        await db.FlatExpenses.AsNoTracking().Where(e => e.Id == id).Select(Projection).FirstAsync(ct);

    private async Task EnsureActiveCategoryAsync(int categoryId, CancellationToken ct)
    {
        if (!await db.ExpenseCategories.AnyAsync(c => c.Id == categoryId && c.IsActive, ct))
            throw new BusinessRuleException($"Category id {categoryId} does not exist or is inactive.");
    }

    private static void Apply(FlatExpense e, FlatExpenseRequest r)
    {
        e.CategoryId = r.CategoryId;
        e.Month = r.Month;
        e.Year = r.Year;
        e.Amount = decimal.Round(r.Amount, 2);
        e.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
    }

    private static readonly System.Linq.Expressions.Expression<Func<FlatExpense, FlatExpenseDto>> Projection = e =>
        new FlatExpenseDto(e.Id, e.FlatId, e.Flat!.FlatNumber, e.CategoryId, e.Category!.Name, e.Month, e.Year,
            e.Amount, e.Description, e.CreatedBy, e.CreatedAt);
}
