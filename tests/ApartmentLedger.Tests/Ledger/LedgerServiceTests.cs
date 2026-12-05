using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Ledger;

public class LedgerServiceTests
{
    private static Scenario SixFlats(SplitMethod split = SplitMethod.Equal) =>
        Scenario.Create(TestDb.Create(), split,
            ("101", 1, 1150), ("102", 1, 980), ("201", 2, 1150), ("202", 2, 980), ("301", 3, 1320), ("302", 3, 1050));

    [Fact]
    public async Task Apartment_ledger_combines_common_share_and_flat_specific_charges()
    {
        var s = SixFlats()
            .Common("Electricity", 30_000m, 10, 2026)
            .Common("Security", 24_000m, 10, 2026)
            .Common("Water", 9_999m, 9, 2026)              // other month – ignored
            .FlatCharge(0, "Misc", 500m, 10, 2026, "Parking")
            .FlatCharge(0, "Repairs", 250m, 10, 2026)
            .FlatCharge(2, "Misc", 100m, 11, 2026);        // other month – ignored

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(54_000m, ledger.TotalCommonExpense);
        Assert.Equal(6, ledger.FlatCount);
        Assert.All(ledger.Flats, r => Assert.Equal(9_000m, r.CommonShare));
        Assert.Equal(9_750m, ledger.Flats.Single(r => r.FlatNumber == "101").TotalDue);
        Assert.Equal(9_000m, ledger.Flats.Single(r => r.FlatNumber == "201").TotalDue);
        Assert.Equal(750m, ledger.TotalFlatSpecific);
        Assert.Equal(54_750m, ledger.GrandTotal);
    }

    [Fact]
    public async Task Category_breakdown_groups_and_sums_common_expenses()
    {
        var s = SixFlats()
            .Common("Electricity", 10_000m, 10, 2026)
            .Common("Electricity", 2_500m, 10, 2026)
            .Common("Security", 24_000m, 10, 2026);

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(2, ledger.CategoryBreakdown.Count);
        var electricity = ledger.CategoryBreakdown.Single(c => c.CategoryName == "Electricity");
        Assert.Equal(12_500m, electricity.Amount);
        Assert.Equal(2, electricity.ItemCount);
        Assert.Equal("Security", ledger.CategoryBreakdown[0].CategoryName); // largest first
    }

    [Fact]
    public async Task Rounding_remainder_goes_to_last_flat_in_floor_then_number_order()
    {
        var s = SixFlats().Common("Electricity", 100m, 10, 2026);

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(["101", "102", "201", "202", "301", "302"], ledger.Flats.Select(f => f.FlatNumber));
        Assert.Equal(100m, ledger.Flats.Sum(f => f.CommonShare));
        Assert.Equal(16.65m, ledger.Flats[^1].CommonShare);  // 5 × 16.67 = 83.35 → last = 16.65
        Assert.Equal(-0.02m, ledger.Flats[^1].RoundingAdjustment);
    }

    [Fact]
    public async Task ByArea_ledger_uses_flat_areas()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.ByArea, ("A1", 1, 1000), ("A2", 1, 3000))
            .Common("Housekeeping", 8_000m, 1, 2026);

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 1, 2026, CancellationToken.None);

        Assert.Equal(2_000m, ledger.Flats[0].CommonShare);
        Assert.Equal(6_000m, ledger.Flats[1].CommonShare);
        Assert.Equal(4_000m, ledger.TotalAreaSqFt);
    }

    [Fact]
    public async Task Soft_deleted_expenses_and_flats_are_excluded()
    {
        var s = SixFlats().Common("Electricity", 6_000m, 10, 2026).Common("Water", 1_000m, 10, 2026);
        s.Db.ApartmentExpenses.Remove(s.Db.ApartmentExpenses.Single(e => e.Amount == 1_000m));
        s.Db.Flats.Remove(s.Flats[5]);
        await s.Db.SaveChangesAsync();

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(6_000m, ledger.TotalCommonExpense);
        Assert.Equal(5, ledger.FlatCount);
        Assert.All(ledger.Flats, f => Assert.Equal(1_200m, f.CommonShare));
    }

    [Fact]
    public async Task Owner_name_reflects_ownership_during_that_month()
    {
        var s = SixFlats()
            .Owner(4, "old", "Old Owner", new DateOnly(2020, 1, 1), new DateOnly(2026, 6, 30))
            .Owner(4, "new", "New Owner", new DateOnly(2026, 7, 1));
        var service = new LedgerService(s.Db);

        var may = await service.GetApartmentLedgerAsync(s.Apartment.Id, 5, 2026, CancellationToken.None);
        var oct = await service.GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal("Old Owner", may.Flats.Single(f => f.FlatNumber == "301").OwnerName);
        Assert.Equal("New Owner", oct.Flats.Single(f => f.FlatNumber == "301").OwnerName);
        Assert.Null(oct.Flats.Single(f => f.FlatNumber == "101").OwnerName);
    }

    [Fact]
    public async Task Flat_ledger_shows_formula_and_itemised_flat_expenses()
    {
        var db = TestDb.Create();
        var s = Scenario.Create(db, SplitMethod.Equal,
            Enumerable.Range(1, 20).Select(i => ($"{100 + i}", 1, 1000m)).ToArray());
        s.Common("Electricity", 20_000m, 10, 2026).Common("Security", 25_000m, 10, 2026)
         .FlatCharge(3, "Misc", 300m, 10, 2026, "Parking");

        var statement = await new LedgerService(db).GetFlatLedgerAsync(s.Flats[3].Id, 10, 2026, CancellationToken.None);

        Assert.Equal(45_000m, statement.TotalCommonExpense);
        Assert.Equal(2_250m, statement.CommonShare);
        Assert.Equal("₹45,000.00 ÷ 20 flats = ₹2,250.00", statement.ShareFormula.Text);
        var item = Assert.Single(statement.FlatExpenses);
        Assert.Equal("Parking", item.Description);
        Assert.Equal(300m, statement.FlatSpecificTotal);
        Assert.Equal(2_550m, statement.TotalPayable);
    }

    [Fact]
    public async Task Flat_ledger_formula_uses_indian_grouping_and_mentions_rounding()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("1", 0, 1), ("2", 0, 1), ("3", 0, 1))
            .Common("Repairs", 1_23_456m, 10, 2026);

        var statement = await new LedgerService(s.Db).GetFlatLedgerAsync(s.Flats[2].Id, 10, 2026, CancellationToken.None);

        Assert.Equal("₹1,23,456.00 ÷ 3 flats = ₹41,152.00", statement.ShareFormula.Text);

        var s2 = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("1", 0, 1), ("2", 0, 1), ("3", 0, 1))
            .Common("Repairs", 100m, 10, 2026);
        var last = await new LedgerService(s2.Db).GetFlatLedgerAsync(s2.Flats[2].Id, 10, 2026, CancellationToken.None);
        Assert.Equal("₹100.00 ÷ 3 flats = ₹33.33 + ₹0.01 rounding adjustment = ₹33.34", last.ShareFormula.Text);
    }

    [Fact]
    public async Task Empty_month_returns_zero_totals()
    {
        var s = SixFlats();
        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 1, 2025, CancellationToken.None);
        Assert.Equal(0m, ledger.GrandTotal);
        Assert.Empty(ledger.CategoryBreakdown);
        Assert.Equal(6, ledger.Flats.Count);
    }

    [Theory]
    [InlineData(0, 2026)]
    [InlineData(13, 2026)]
    [InlineData(5, 1999)]
    public async Task Invalid_period_is_rejected(int month, int year)
    {
        var s = SixFlats();
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, month, year, CancellationToken.None));
    }

    [Fact]
    public async Task Unknown_apartment_or_flat_is_not_found()
    {
        var service = new LedgerService(SixFlats().Db);
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetApartmentLedgerAsync(999, 1, 2026, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => service.GetFlatLedgerAsync(999, 1, 2026, CancellationToken.None));
    }

    private static Scenario ThreeFlatsWithUnassignedExcluded(DateOnly? excludeFrom, SplitMethod split = SplitMethod.Equal)
    {
        var s = Scenario.Create(TestDb.Create(), split, ("101", 1, 1000), ("102", 1, 1000), ("201", 2, 2000))
            .Owner(0, "u1", "Asha", new DateOnly(2026, 1, 1))
            .Owner(1, "u2", "Ravi", new DateOnly(2026, 1, 1));
        s.Flats[2].ExcludeWhenUnassignedFrom = excludeFrom;   // flat 201 has no owner
        s.Db.SaveChanges();
        return s;
    }

    [Fact]
    public async Task Unassigned_flat_set_to_be_excluded_pays_no_common_share_and_others_absorb_it()
    {
        var s = ThreeFlatsWithUnassignedExcluded(new DateOnly(2026, 10, 1))
            .Common("Electricity", 9_000m, 10, 2026)
            .FlatCharge(2, "Misc", 300m, 10, 2026);

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(2, ledger.FlatCount);
        Assert.Equal(4_500m, ledger.Flats[0].CommonShare);
        Assert.Equal(4_500m, ledger.Flats[1].CommonShare);
        var excluded = ledger.Flats[2];
        Assert.True(excluded.IsExcluded);
        Assert.Equal(0m, excluded.CommonShare);
        Assert.Equal(300m, excluded.TotalDue);               // flat-specific charges still apply
        Assert.Equal(9_000m, ledger.Flats.Sum(f => f.CommonShare));
        Assert.Equal(9_300m, ledger.GrandTotal);

        var statement = await new LedgerService(s.Db).GetFlatLedgerAsync(s.Flats[2].Id, 10, 2026, CancellationToken.None);
        Assert.True(statement.ShareFormula.IsExcluded);
        Assert.Equal(0m, statement.CommonShare);
        Assert.Contains("Excluded", statement.ShareFormula.Text);
    }

    [Fact]
    public async Task ByArea_split_leaves_out_area_of_excluded_flat()
    {
        var s = ThreeFlatsWithUnassignedExcluded(new DateOnly(2026, 1, 1), SplitMethod.ByArea)
            .Common("Electricity", 9_000m, 10, 2026);

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(2_000m, ledger.TotalAreaSqFt);
        Assert.Equal(4_500m, ledger.Flats[0].CommonShare);
        Assert.Equal(0m, ledger.Flats[2].CommonShare);
    }

    [Fact]
    public async Task Exclusion_does_not_apply_before_its_start_month_or_while_flat_has_an_owner()
    {
        var s = ThreeFlatsWithUnassignedExcluded(new DateOnly(2026, 10, 1))
            .Owner(2, "u3", "Meena", new DateOnly(2026, 11, 20))   // owned from late November
            .Common("Electricity", 9_000m, 9, 2026)
            .Common("Electricity", 9_000m, 10, 2026)
            .Common("Electricity", 9_000m, 11, 2026);
        var service = new LedgerService(s.Db);

        var september = await service.GetApartmentLedgerAsync(s.Apartment.Id, 9, 2026, CancellationToken.None);
        var october = await service.GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        var november = await service.GetApartmentLedgerAsync(s.Apartment.Id, 11, 2026, CancellationToken.None);

        Assert.All(september.Flats, f => Assert.Equal(3_000m, f.CommonShare));   // before the exclusion starts
        Assert.True(october.Flats[2].IsExcluded);
        Assert.All(november.Flats, f => Assert.Equal(3_000m, f.CommonShare));    // owned for part of the month
    }

    [Fact]
    public async Task Account_positions_use_the_split_without_excluded_flats()
    {
        var s = ThreeFlatsWithUnassignedExcluded(new DateOnly(2026, 10, 1)).Common("Electricity", 9_000m, 10, 2026);

        var positions = await new LedgerService(s.Db).GetAccountPositionsAsync(s.Apartment.Id, null, CancellationToken.None);

        Assert.Equal(4_500m, positions.Single(p => p.FlatId == s.Flats[0].Id).Position.TotalPayable);
        Assert.Equal(0m, positions.Single(p => p.FlatId == s.Flats[2].Id).Position.TotalPayable);
    }

    [Fact]
    public async Task If_every_flat_would_be_excluded_all_flats_share_the_expenses()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000))
            .Common("Electricity", 1_000m, 10, 2026);
        foreach (var f in s.Flats) f.ExcludeWhenUnassignedFrom = new DateOnly(2026, 1, 1);
        s.Db.SaveChanges();

        var ledger = await new LedgerService(s.Db).GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.All(ledger.Flats, f => { Assert.False(f.IsExcluded); Assert.Equal(500m, f.CommonShare); });
    }
}
