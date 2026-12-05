using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Categories;
using ApartmentLedger.Application.Features.Flats;
using ApartmentLedger.Application.Features.Owners;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;
using FluentValidation;

namespace ApartmentLedger.Tests.Services;

public class FlatAndOwnerServiceTests
{
    private static (Scenario S, FlatService Flats, FlatOwnerService Owners) Setup()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("G1", 0, 800));
        return (s,
            new FlatService(s.Db, new FlatRequestValidator(), new BulkFlatRequestValidator()),
            new FlatOwnerService(s.Db, new AssignOwnerRequestValidator(), new UpdateOwnerRequestValidator()));
    }

    [Fact]
    public async Task Bulk_create_builds_a_numeric_range_and_derives_floor()
    {
        var (s, flats, _) = Setup();

        var result = await flats.BulkCreateAsync(s.Apartment.Id, new BulkFlatRequest { From = 101, To = 110, AreaSqFt = 1100 }, CancellationToken.None);

        Assert.Equal(10, result.Created);
        Assert.Equal("101", result.Flats[0].FlatNumber);
        Assert.Equal("110", result.Flats[^1].FlatNumber);
        Assert.All(result.Flats, f => Assert.Equal(1, f.Floor));
    }

    [Fact]
    public async Task Bulk_create_rejects_duplicates_atomically()
    {
        var (s, flats, _) = Setup();
        await flats.CreateAsync(s.Apartment.Id, new FlatRequest { FlatNumber = "105", Floor = 1, AreaSqFt = 900 }, CancellationToken.None);

        await Assert.ThrowsAsync<ConflictException>(() =>
            flats.BulkCreateAsync(s.Apartment.Id, new BulkFlatRequest { From = 101, To = 110, AreaSqFt = 1100 }, CancellationToken.None));

        var all = await flats.GetPagedAsync(s.Apartment.Id, new FlatQuery { PageSize = 100 }, CancellationToken.None);
        Assert.Equal(2, all.TotalCount); // G1 + 105 only
    }

    [Fact]
    public async Task Deleted_flat_number_can_be_reused()
    {
        var (s, flats, _) = Setup();
        await flats.DeleteAsync(s.Flats[0].Id, CancellationToken.None);

        var flat = await flats.CreateAsync(s.Apartment.Id, new FlatRequest { FlatNumber = "G1", Floor = 0, AreaSqFt = 800 }, CancellationToken.None);
        Assert.NotEqual(s.Flats[0].Id, flat.Id);
    }

    [Fact]
    public async Task Flat_list_is_paged_and_searchable()
    {
        var (s, flats, _) = Setup();
        await flats.BulkCreateAsync(s.Apartment.Id, new BulkFlatRequest { From = 1, To = 25, Prefix = "B-", Floor = 2, AreaSqFt = 700 }, CancellationToken.None);

        var page2 = await flats.GetPagedAsync(s.Apartment.Id, new FlatQuery { Page = 2, PageSize = 10, Search = "B-" }, CancellationToken.None);

        Assert.Equal(25, page2.TotalCount);
        Assert.Equal(3, page2.TotalPages);
        Assert.Equal(10, page2.Items.Count);
    }

    [Fact]
    public async Task Assigning_a_new_owner_closes_the_previous_ownership()
    {
        var (s, _, owners) = Setup();
        s.User("u1", "First Owner");
        s.User("u2", "Second Owner");
        var flatId = s.Flats[0].Id;

        await owners.AssignAsync(flatId, new AssignOwnerRequest { UserId = "u1", OwnershipStartDate = new DateOnly(2020, 1, 1) }, CancellationToken.None);
        var result = await owners.AssignAsync(flatId, new AssignOwnerRequest { UserId = "u2", OwnershipStartDate = new DateOnly(2026, 4, 1) }, CancellationToken.None);

        Assert.Equal("Second Owner", result.Current!.OwnerName);
        Assert.Equal(2, result.History.Count);
        Assert.Equal(new DateOnly(2026, 3, 31), result.History.Single(h => h.UserId == "u1").OwnershipEndDate);
    }

    [Fact]
    public async Task Admin_accounts_cannot_be_assigned_as_owners()
    {
        var (s, _, owners) = Setup();
        s.User("adm", "Admin User", Roles.Admin);

        await Assert.ThrowsAsync<BusinessRuleException>(() => owners.AssignAsync(s.Flats[0].Id,
            new AssignOwnerRequest { UserId = "adm", OwnershipStartDate = new DateOnly(2026, 1, 1) }, CancellationToken.None));
    }

    [Fact]
    public async Task New_ownership_must_start_after_current_one()
    {
        var (s, _, owners) = Setup();
        s.Owner(0, "u1", "First", new DateOnly(2024, 1, 1));
        s.User("u2", "Second");

        await Assert.ThrowsAsync<BusinessRuleException>(() => owners.AssignAsync(s.Flats[0].Id,
            new AssignOwnerRequest { UserId = "u2", OwnershipStartDate = new DateOnly(2023, 1, 1) }, CancellationToken.None));
    }

    [Fact]
    public async Task Category_in_use_cannot_be_deleted_but_unused_can()
    {
        var (s, _, _) = Setup();
        var categories = new CategoryService(s.Db, new CategoryRequestValidator());
        s.Common("Water", 10m, 1, 2026);

        await Assert.ThrowsAsync<ConflictException>(() => categories.DeleteAsync(s.Categories["Water"].Id, CancellationToken.None));
        await categories.DeleteAsync(s.Categories["Sinking Fund"].Id, CancellationToken.None);

        var all = await categories.GetAllAsync(includeInactive: true, CancellationToken.None);
        Assert.DoesNotContain(all, c => c.Name == "Sinking Fund");
        Assert.True(all.Single(c => c.Name == "Water").IsInUse);
    }

    [Fact]
    public async Task Duplicate_category_names_conflict()
    {
        var (s, _, _) = Setup();
        var categories = new CategoryService(s.Db, new CategoryRequestValidator());
        await Assert.ThrowsAsync<ConflictException>(() => categories.CreateAsync(new CategoryRequest { Name = "Water" }, CancellationToken.None));
        await Assert.ThrowsAsync<ValidationException>(() => categories.CreateAsync(new CategoryRequest { Name = "" }, CancellationToken.None));
    }

    [Fact]
    public void Month_period_previous_of_handles_year_boundary()
    {
        Assert.Equal(new MonthPeriod(2025, 12), MonthPeriod.PreviousOf(new DateOnly(2026, 1, 31)));
        Assert.Equal(new MonthPeriod(2026, 2), MonthPeriod.PreviousOf(new DateOnly(2026, 3, 31)));
    }
}
