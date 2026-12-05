using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Me;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Services;

public class OwnerPortalServiceTests
{
    private static (Scenario S, OwnerPortalService Service, FakeClock Clock) Setup(DateOnly today)
    {
        var clock = new FakeClock(today);
        var db = TestDb.Create(clock);
        var s = Scenario.Create(db, SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000), ("201", 2, 1000), ("202", 2, 1000))
            .Owner(0, "ravi", "Ravi", new DateOnly(2020, 1, 1))
            .Owner(3, "ravi", "Ravi", new DateOnly(2022, 1, 1))
            .Owner(1, "priya", "Priya", new DateOnly(2020, 1, 1))
            .Owner(2, "former", "Former Owner", new DateOnly(2019, 1, 1), new DateOnly(2025, 12, 31))
            .Owner(2, "arjun", "Arjun", new DateOnly(2026, 1, 1));
        return (s, new OwnerPortalService(db, new LedgerService(db), clock), clock);
    }

    [Fact]
    public async Task My_flats_returns_only_currently_owned_flats()
    {
        var (_, service, _) = Setup(new DateOnly(2026, 11, 15));

        var flats = await service.GetMyFlatsAsync("ravi", CancellationToken.None);

        Assert.Equal(["101", "202"], flats.Select(f => f.FlatNumber));
        Assert.Empty(await service.GetMyFlatsAsync("former", CancellationToken.None));
    }

    [Fact]
    public async Task Ledger_defaults_to_previous_month()
    {
        var (s, service, _) = Setup(new DateOnly(2026, 11, 28));
        s.Common("Security", 4_000m, 10, 2026).Common("Security", 8_000m, 11, 2026);

        var ledger = await service.GetMyLedgerAsync("priya", null, null, null, CancellationToken.None);

        Assert.Equal((10, 2026), (ledger.Month, ledger.Year));
        Assert.Equal(1_000m, ledger.CommonShare);
        Assert.Equal("102", ledger.FlatNumber);
    }

    [Fact]
    public async Task Previous_month_wraps_to_december_of_last_year_in_january()
    {
        var (_, service, _) = Setup(new DateOnly(2027, 1, 3));

        var ledger = await service.GetMyLedgerAsync("priya", null, null, null, CancellationToken.None);

        Assert.Equal((12, 2026), (ledger.Month, ledger.Year));
    }

    [Fact]
    public async Task Explicit_period_and_flat_are_honoured()
    {
        var (s, service, _) = Setup(new DateOnly(2026, 11, 15));
        s.Common("Water", 2_000m, 3, 2026).FlatCharge(3, "Misc", 99m, 3, 2026);

        var ledger = await service.GetMyLedgerAsync("ravi", s.Flats[3].Id, 3, 2026, CancellationToken.None);

        Assert.Equal("202", ledger.FlatNumber);
        Assert.Equal(599m, ledger.TotalPayable);
    }

    [Fact]
    public async Task Owner_cannot_read_another_owners_flat()
    {
        var (s, service, _) = Setup(new DateOnly(2026, 11, 15));

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetMyLedgerAsync("priya", s.Flats[0].Id, 10, 2026, CancellationToken.None));
    }

    [Fact]
    public async Task Former_owner_loses_access_after_ownership_ends()
    {
        var (s, service, _) = Setup(new DateOnly(2026, 11, 15));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetMyLedgerAsync("former", s.Flats[2].Id, 6, 2025, CancellationToken.None));
    }

    [Fact]
    public async Task Owner_of_deleted_flat_loses_access()
    {
        var (s, service, _) = Setup(new DateOnly(2026, 11, 15));
        var flatService = new ApartmentLedger.Application.Features.Flats.FlatService(s.Db,
            new ApartmentLedger.Application.Features.Flats.FlatRequestValidator(),
            new ApartmentLedger.Application.Features.Flats.BulkFlatRequestValidator());
        await flatService.DeleteAsync(s.Flats[3].Id, CancellationToken.None);

        Assert.Equal(["101"], (await service.GetMyFlatsAsync("ravi", CancellationToken.None)).Select(f => f.FlatNumber));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            service.GetMyLedgerAsync("ravi", s.Flats[3].Id, 10, 2026, CancellationToken.None));
    }

    [Fact]
    public async Task Only_one_of_month_or_year_is_rejected()
    {
        var (_, service, _) = Setup(new DateOnly(2026, 11, 15));
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            service.GetMyLedgerAsync("priya", null, 5, null, CancellationToken.None));
    }
}
