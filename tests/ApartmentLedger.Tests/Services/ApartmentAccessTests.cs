using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Security;
using ApartmentLedger.Application.Features.Apartments;
using ApartmentLedger.Application.Features.Dashboard;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Persistence;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Services;

public class ApartmentAccessTests
{
    private const string ManagerId = "manager-id";

    /// <summary>Two apartments ("Test Towers" with 2 flats, "Other Heights" with 1 flat); the manager is assigned to the first only.</summary>
    private static (Scenario S, Apartment Other, Flat OtherFlat) Setup()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000));
        var other = new Apartment { Name = "Other Heights", Address = "2 Side St", City = "Pune", TotalFlats = 1 };
        var otherFlat = new Flat { Apartment = other, FlatNumber = "A1", Floor = 0, AreaSqFt = 900, IsOccupied = true };
        s.Db.Apartments.Add(other);
        s.Db.Flats.Add(otherFlat);
        s.User(ManagerId, "Meera", Roles.ApartmentAdmin);
        s.Db.ApartmentAdminAssignments.Add(new ApartmentAdminAssignment { ApartmentId = s.Apartment.Id, UserId = ManagerId });
        s.Db.SaveChanges();

        s.Common("Electricity", 1000m, 10, 2026);
        s.Db.ApartmentExpenses.Add(new ApartmentExpense
        {
            ApartmentId = other.Id, CategoryId = s.Categories["Electricity"].Id, Month = 10, Year = 2026, Amount = 5000m,
            ExpenseDate = new DateOnly(2026, 10, 1)
        });
        s.Db.SaveChanges();
        return (s, other, otherFlat);
    }

    private static ApartmentAccess Access(ApplicationDbContext db, string userId, string role) =>
        new(db, new FakeCurrentUser(userId, userId + "@test.local", role));

    [Fact]
    public async Task Admin_can_access_every_apartment()
    {
        var (s, other, otherFlat) = Setup();
        var access = Access(s.Db, "admin-id", Roles.Admin);

        Assert.Null(await access.GetApartmentIdsAsync(default));
        await access.EnsureApartmentAsync(other.Id, default);
        await access.EnsureFlatAsync(otherFlat.Id, default);
    }

    [Fact]
    public async Task Apartment_admin_is_limited_to_assigned_apartments()
    {
        var (s, other, otherFlat) = Setup();
        var access = Access(s.Db, ManagerId, Roles.ApartmentAdmin);

        Assert.Equal([s.Apartment.Id], await access.GetApartmentIdsAsync(default));
        await access.EnsureApartmentAsync(s.Apartment.Id, default);
        await access.EnsureFlatAsync(s.Flats[0].Id, default);

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => access.EnsureApartmentAsync(other.Id, default));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => access.EnsureFlatAsync(otherFlat.Id, default));
    }

    [Fact]
    public async Task Unknown_flat_passes_so_the_endpoint_returns_404()
    {
        var (s, _, _) = Setup();
        await Access(s.Db, ManagerId, Roles.ApartmentAdmin).EnsureFlatAsync(99_999, default);
    }

    [Fact]
    public async Task Flat_owner_has_no_apartment_access()
    {
        var (s, _, _) = Setup();
        var access = Access(s.Db, "owner-id", Roles.FlatOwner);

        Assert.Empty((await access.GetApartmentIdsAsync(default))!);
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => access.EnsureApartmentAsync(s.Apartment.Id, default));
    }

    [Fact]
    public async Task Apartment_list_shows_only_assigned_apartments()
    {
        var (s, _, _) = Setup();
        var service = new ApartmentService(s.Db, new ApartmentRequestValidator(), Access(s.Db, ManagerId, Roles.ApartmentAdmin));

        var page = await service.GetPagedAsync(new PagedRequest { Page = 1, PageSize = 10 }, default);

        Assert.Equal(1, page.TotalCount);
        Assert.Equal("Test Towers", Assert.Single(page.Items).Name);
    }

    [Fact]
    public async Task Admin_apartment_list_shows_all()
    {
        var (s, _, _) = Setup();
        var service = new ApartmentService(s.Db, new ApartmentRequestValidator(), Access(s.Db, "admin-id", Roles.Admin));

        var page = await service.GetPagedAsync(new PagedRequest { Page = 1, PageSize = 10 }, default);

        Assert.Equal(2, page.TotalCount);
    }

    [Fact]
    public async Task Dashboard_counts_only_assigned_apartments()
    {
        var (s, _, _) = Setup();
        var clock = new FakeClock(new DateOnly(2026, 11, 15));
        var scoped = await new DashboardService(s.Db, clock, Access(s.Db, ManagerId, Roles.ApartmentAdmin)).GetAdminSummaryAsync(default);
        var all = await new DashboardService(s.Db, clock, Access(s.Db, "admin-id", Roles.Admin)).GetAdminSummaryAsync(default);

        Assert.Equal(1, scoped.Apartments);
        Assert.Equal(2, scoped.Flats);
        Assert.Equal(1, scoped.ActiveAdmins);
        Assert.Equal(1000m, scoped.RecentMonths.Single(m => m is { Month: 10, Year: 2026 }).CommonExpenses);

        Assert.Equal(2, all.Apartments);
        Assert.Equal(3, all.Flats);
        Assert.Equal(6000m, all.RecentMonths.Single(m => m is { Month: 10, Year: 2026 }).CommonExpenses);
    }
}
