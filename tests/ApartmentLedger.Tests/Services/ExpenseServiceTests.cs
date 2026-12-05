using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.ApartmentExpenses;
using ApartmentLedger.Application.Features.FlatExpenses;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Tests.Services;

public class ExpenseServiceTests
{
    private static (Scenario S, ApartmentExpenseService Service) Setup()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000));
        return (s, new ApartmentExpenseService(s.Db, new ApartmentExpenseRequestValidator(), new SaveMonthlyExpensesRequestValidator()));
    }

    private static ApartmentExpenseRequest Request(int categoryId, decimal amount, int month = 10, int year = 2026) =>
        new() { CategoryId = categoryId, Amount = amount, Month = month, Year = year, Description = " Bill " };

    [Fact]
    public async Task Create_sets_audit_fields_default_date_and_trims()
    {
        var (s, service) = Setup();

        var dto = await service.CreateAsync(s.Apartment.Id, Request(s.Categories["Water"].Id, 1_234.5m), CancellationToken.None);

        Assert.Equal("Water", dto.CategoryName);
        Assert.Equal(new DateOnly(2026, 10, 1), dto.ExpenseDate);
        Assert.Equal("Bill", dto.Description);
        Assert.Equal("admin@test.local", dto.CreatedBy);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10.123)]
    public async Task Invalid_amounts_are_rejected(decimal amount)
    {
        var (s, service) = Setup();
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(s.Apartment.Id, Request(s.Categories["Water"].Id, amount), CancellationToken.None));
    }

    [Fact]
    public async Task Invalid_month_is_rejected()
    {
        var (s, service) = Setup();
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateAsync(s.Apartment.Id, Request(s.Categories["Water"].Id, 10m, month: 13), CancellationToken.None));
    }

    [Fact]
    public async Task Inactive_category_cannot_be_used_for_new_expenses()
    {
        var (s, service) = Setup();
        s.Categories["Misc"].IsActive = false;
        await s.Db.SaveChangesAsync();

        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.CreateAsync(s.Apartment.Id, Request(s.Categories["Misc"].Id, 10m), CancellationToken.None));
    }

    [Fact]
    public async Task Save_month_creates_updates_and_deletes_in_one_call()
    {
        var (s, service) = Setup();
        var keep = await service.CreateAsync(s.Apartment.Id, Request(s.Categories["Water"].Id, 100m), CancellationToken.None);
        var drop = await service.CreateAsync(s.Apartment.Id, Request(s.Categories["Security"].Id, 200m), CancellationToken.None);

        var result = await service.SaveMonthAsync(s.Apartment.Id, new SaveMonthlyExpensesRequest
        {
            Month = 10,
            Year = 2026,
            Items =
            [
                new() { Id = keep.Id, CategoryId = s.Categories["Water"].Id, Amount = 150m, Description = "Updated" },
                new() { CategoryId = s.Categories["Electricity"].Id, Amount = 1_000m }
            ],
            DeletedIds = [drop.Id]
        }, CancellationToken.None);

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(1_150m, result.Total);
        Assert.Equal("Updated", result.Items.Single(i => i.Id == keep.Id).Description);
        // Deleted row is soft-deleted, not removed.
        var deleted = await s.Db.ApartmentExpenses.IgnoreQueryFilters().SingleAsync(e => e.Id == drop.Id);
        Assert.True(deleted.IsDeleted);
        Assert.Equal("admin@test.local", deleted.DeletedBy);
    }

    [Fact]
    public async Task Save_month_rejects_ids_from_another_month()
    {
        var (s, service) = Setup();
        var other = await service.CreateAsync(s.Apartment.Id, Request(s.Categories["Water"].Id, 100m, month: 9), CancellationToken.None);

        await Assert.ThrowsAsync<NotFoundException>(() => service.SaveMonthAsync(s.Apartment.Id, new SaveMonthlyExpensesRequest
        {
            Month = 10, Year = 2026, DeletedIds = [other.Id]
        }, CancellationToken.None));
    }

    [Fact]
    public async Task Get_month_returns_items_and_total()
    {
        var (s, service) = Setup();
        s.Common("Water", 100m, 10, 2026).Common("Security", 250.75m, 10, 2026).Common("Security", 999m, 11, 2026);

        var month = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(2, month.Items.Count);
        Assert.Equal(350.75m, month.Total);
    }

    [Fact]
    public async Task Flat_expense_crud_is_scoped_to_its_flat()
    {
        var (s, _) = Setup();
        var service = new FlatExpenseService(s.Db, new FlatExpenseRequestValidator());
        var request = new FlatExpenseRequest { CategoryId = s.Categories["Misc"].Id, Amount = 500m, Month = 10, Year = 2026, Description = "Parking" };

        var created = await service.CreateAsync(s.Flats[0].Id, request, CancellationToken.None);
        Assert.Equal("101", created.FlatNumber);

        // Using another flat's id in the route must not find the expense.
        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(s.Flats[1].Id, created.Id, CancellationToken.None));

        var month = await service.GetMonthAsync(s.Flats[0].Id, 10, 2026, CancellationToken.None);
        Assert.Equal(500m, month.Total);

        var apartmentMonth = await service.GetApartmentMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Single(apartmentMonth.Items);
    }
}
