using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.ApartmentExpenses;

public interface IApartmentExpenseService
{
    Task<MonthlyApartmentExpensesDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct);
    Task<ApartmentExpenseDto> CreateAsync(int apartmentId, ApartmentExpenseRequest request, CancellationToken ct);
    Task<ApartmentExpenseDto> UpdateAsync(int apartmentId, int id, ApartmentExpenseRequest request, CancellationToken ct);
    Task DeleteAsync(int apartmentId, int id, CancellationToken ct);
    Task<MonthlyApartmentExpensesDto> SaveMonthAsync(int apartmentId, SaveMonthlyExpensesRequest request, CancellationToken ct);
}

public sealed class ApartmentExpenseService(
    IApplicationDbContext db,
    IValidator<ApartmentExpenseRequest> validator,
    IValidator<SaveMonthlyExpensesRequest> batchValidator) : IApartmentExpenseService
{
    public async Task<MonthlyApartmentExpensesDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var apartment = await db.Apartments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == apartmentId, ct)
                        ?? throw NotFoundException.For("Apartment", apartmentId);

        var items = await db.ApartmentExpenses.AsNoTracking()
            .Where(e => e.ApartmentId == apartmentId && e.Month == period.Month && e.Year == period.Year)
            .OrderBy(e => e.Category!.Name).ThenBy(e => e.Id)
            .Select(Projection)
            .ToListAsync(ct);

        return new MonthlyApartmentExpensesDto(apartmentId, apartment.Name, period.Month, period.Year, items, items.Sum(i => i.Amount));
    }

    public async Task<ApartmentExpenseDto> CreateAsync(int apartmentId, ApartmentExpenseRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        await EnsureApartmentAsync(apartmentId, ct);
        await EnsureActiveCategoriesAsync([request.CategoryId], ct);

        var expense = new ApartmentExpense { ApartmentId = apartmentId };
        Apply(expense, request.CategoryId, request.Month, request.Year, request.Amount, request.ExpenseDate, request.Description, request.BillReference);
        db.ApartmentExpenses.Add(expense);
        await db.SaveChangesAsync(ct);
        return await GetAsync(expense.Id, ct);
    }

    public async Task<ApartmentExpenseDto> UpdateAsync(int apartmentId, int id, ApartmentExpenseRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var expense = await db.ApartmentExpenses.FirstOrDefaultAsync(e => e.Id == id && e.ApartmentId == apartmentId, ct)
                      ?? throw NotFoundException.For("Expense", id);
        if (expense.CategoryId != request.CategoryId)
            await EnsureActiveCategoriesAsync([request.CategoryId], ct);

        Apply(expense, request.CategoryId, request.Month, request.Year, request.Amount, request.ExpenseDate, request.Description, request.BillReference);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int apartmentId, int id, CancellationToken ct)
    {
        var expense = await db.ApartmentExpenses.FirstOrDefaultAsync(e => e.Id == id && e.ApartmentId == apartmentId, ct)
                      ?? throw NotFoundException.For("Expense", id);
        db.ApartmentExpenses.Remove(expense);
        await db.SaveChangesAsync(ct);
    }

    public async Task<MonthlyApartmentExpensesDto> SaveMonthAsync(int apartmentId, SaveMonthlyExpensesRequest request, CancellationToken ct)
    {
        await batchValidator.EnsureValidAsync(request, ct);
        await EnsureApartmentAsync(apartmentId, ct);

        var existing = await db.ApartmentExpenses
            .Where(e => e.ApartmentId == apartmentId && e.Month == request.Month && e.Year == request.Year)
            .ToDictionaryAsync(e => e.Id, ct);

        var unknownIds = request.Items.Where(i => i.Id.HasValue).Select(i => i.Id!.Value)
            .Concat(request.DeletedIds)
            .Where(id => !existing.ContainsKey(id))
            .ToList();
        if (unknownIds.Count > 0)
            throw new NotFoundException($"Expense line item(s) not found for this apartment/month: {string.Join(", ", unknownIds)}.");

        // New rows and rows whose category changed must use an active category.
        var categoriesToCheck = request.Items
            .Where(i => i.Id is null || existing[i.Id.Value].CategoryId != i.CategoryId)
            .Select(i => i.CategoryId).Distinct().ToList();
        await EnsureActiveCategoriesAsync(categoriesToCheck, ct);

        foreach (var id in request.DeletedIds)
            db.ApartmentExpenses.Remove(existing[id]);

        foreach (var line in request.Items)
        {
            var entity = line.Id is { } id ? existing[id] : new ApartmentExpense { ApartmentId = apartmentId };
            Apply(entity, line.CategoryId, request.Month, request.Year, line.Amount, line.ExpenseDate, line.Description, line.BillReference);
            if (line.Id is null) db.ApartmentExpenses.Add(entity);
        }

        await db.SaveChangesAsync(ct);
        return await GetMonthAsync(apartmentId, request.Month, request.Year, ct);
    }

    private async Task<ApartmentExpenseDto> GetAsync(int id, CancellationToken ct) =>
        await db.ApartmentExpenses.AsNoTracking().Where(e => e.Id == id).Select(Projection).FirstAsync(ct);

    private async Task EnsureApartmentAsync(int apartmentId, CancellationToken ct)
    {
        if (!await db.Apartments.AnyAsync(a => a.Id == apartmentId, ct))
            throw NotFoundException.For("Apartment", apartmentId);
    }

    private async Task EnsureActiveCategoriesAsync(IReadOnlyCollection<int> categoryIds, CancellationToken ct)
    {
        if (categoryIds.Count == 0) return;
        var active = await db.ExpenseCategories.Where(c => categoryIds.Contains(c.Id) && c.IsActive).Select(c => c.Id).ToListAsync(ct);
        var invalid = categoryIds.Except(active).ToList();
        if (invalid.Count > 0)
            throw new BusinessRuleException($"Category id(s) {string.Join(", ", invalid)} do not exist or are inactive.");
    }

    private static void Apply(ApartmentExpense e, int categoryId, int month, int year, decimal amount,
        DateOnly? expenseDate, string? description, string? billReference)
    {
        e.CategoryId = categoryId;
        e.Month = month;
        e.Year = year;
        e.Amount = decimal.Round(amount, 2);
        e.ExpenseDate = expenseDate ?? new DateOnly(year, month, 1);
        e.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        e.BillReference = string.IsNullOrWhiteSpace(billReference) ? null : billReference.Trim();
    }

    private static readonly System.Linq.Expressions.Expression<Func<ApartmentExpense, ApartmentExpenseDto>> Projection = e =>
        new ApartmentExpenseDto(e.Id, e.ApartmentId, e.CategoryId, e.Category!.Name, e.Month, e.Year, e.Amount,
            e.ExpenseDate, e.Description, e.BillReference, e.CreatedBy, e.CreatedAt);
}
