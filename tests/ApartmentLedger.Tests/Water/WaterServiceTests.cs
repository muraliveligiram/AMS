using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Application.Features.Water;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Tests.Water;

public class WaterServiceTests
{
    private static (Scenario S, WaterService Service) Setup()
    {
        var s = Scenario.Create(TestDb.Create(), SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000), ("201", 2, 1000));
        return (s, new WaterService(s.Db, new SaveMonthlyWaterRequestValidator()));
    }

    private static SaveMonthlyWaterRequest Request(int month, int year, params (int FlatId, decimal? Opening, decimal? Closing)[] readings) => new()
    {
        Month = month, Year = year,
        Readings = readings.Select(r => new WaterReadingLineRequest { FlatId = r.FlatId, OpeningReading = r.Opening, ClosingReading = r.Closing }).ToList()
    };

    [Fact]
    public async Task First_month_records_opening_and_closing_and_charges_by_consumption()
    {
        var (s, service) = Setup();
        var request = Request(10, 2026, (s.Flats[0].Id, 1_000m, 11_000m), (s.Flats[1].Id, 500m, 15_500m), (s.Flats[2].Id, 0m, 5_000m));
        request.Tankers = [new() { TankerCount = 10, PricePerTanker = 1_200m, Description = "Sri Sai Water" }];

        var month = await service.SaveMonthAsync(s.Apartment.Id, request, CancellationToken.None);

        Assert.Equal(12_000m, month.TotalCost);
        Assert.Equal(10, month.TankerCount);
        Assert.Equal(30_000m, month.TotalLiters);
        Assert.Equal(0.4m, month.RatePerLiter);
        Assert.Equal([10_000m, 15_000m, 5_000m], month.Readings.Select(r => r.Consumption!.Value));
        Assert.Equal([4_000m, 6_000m, 2_000m], month.Readings.Select(r => r.Charge));
        Assert.Equal(0, month.FlatsMissingReading);
    }

    [Fact]
    public async Task Next_month_opening_is_carried_forward_from_previous_closing()
    {
        var (s, service) = Setup();
        s.Meter(0, 1_000m, 11_000m, 10, 2026).Meter(1, 500m, null, 10, 2026);

        var november = await service.GetMonthAsync(s.Apartment.Id, 11, 2026, CancellationToken.None);

        var r101 = november.Readings.Single(r => r.FlatNumber == "101");
        Assert.Equal((11_000m, true, (int?)null), (r101.OpeningReading!.Value, r101.OpeningCarriedForward, r101.ReadingId));
        Assert.Null(november.Readings.Single(r => r.FlatNumber == "102").OpeningReading); // October had no closing
    }

    [Fact]
    public async Task Correcting_a_closing_reading_moves_next_months_carried_opening()
    {
        var (s, service) = Setup();
        s.Meter(0, 1_000m, 11_000m, 10, 2026).Meter(0, 11_000m, 20_000m, 11, 2026);

        await service.SaveMonthAsync(s.Apartment.Id, Request(10, 2026, (s.Flats[0].Id, 1_000m, 12_000m)), CancellationToken.None);

        var november = await s.Db.WaterMeterReadings.AsNoTracking().SingleAsync(r => r.Month == 11);
        Assert.Equal(12_000m, november.OpeningReading);
    }

    [Fact]
    public async Task A_deliberately_changed_opening_is_not_overwritten()
    {
        var (s, service) = Setup();
        s.Meter(0, 1_000m, 11_000m, 10, 2026).Meter(0, 0m, 3_000m, 11, 2026); // meter replaced in November

        await service.SaveMonthAsync(s.Apartment.Id, Request(10, 2026, (s.Flats[0].Id, 1_000m, 12_000m)), CancellationToken.None);

        Assert.Equal(0m, (await s.Db.WaterMeterReadings.AsNoTracking().SingleAsync(r => r.Month == 11)).OpeningReading);
    }

    [Fact]
    public async Task Clearing_both_readings_removes_the_row()
    {
        var (s, service) = Setup();
        s.Meter(0, 1_000m, 11_000m, 10, 2026);

        await service.SaveMonthAsync(s.Apartment.Id, Request(10, 2026, (s.Flats[0].Id, null, null)), CancellationToken.None);

        Assert.Empty(await s.Db.WaterMeterReadings.ToListAsync());
    }

    [Fact]
    public async Task Missing_readings_are_counted_and_unmetered_cost_is_reported()
    {
        var (s, service) = Setup();
        s.Tankers(2, 1_000m, 10, 2026).Meter(0, 0m, null, 10, 2026);

        var month = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        Assert.Equal(3, month.FlatsMissingReading);
        Assert.Equal(2_000m, month.Unallocated);
        Assert.Null(month.RatePerLiter);
    }

    [Theory]
    [InlineData(100.0, 50.0)]  // closing below opening
    [InlineData(null, 50.0)]   // closing without opening
    [InlineData(-1.0, null)]   // negative
    [InlineData(10.123, null)] // too many decimals
    public async Task Invalid_readings_are_rejected(double? opening, double? closing)
    {
        var (s, service) = Setup();
        await Assert.ThrowsAsync<ValidationException>(() => service.SaveMonthAsync(s.Apartment.Id,
            Request(10, 2026, (s.Flats[0].Id, (decimal?)opening, (decimal?)closing)), CancellationToken.None));
    }

    [Fact]
    public async Task Readings_for_another_apartments_flat_are_rejected()
    {
        var (s, service) = Setup();
        Scenario.Create(s.Db, SplitMethod.Equal, ("A1", 1, 1000));
        var foreignFlat = s.Db.Flats.Single(f => f.FlatNumber == "A1");

        await Assert.ThrowsAsync<BusinessRuleException>(() => service.SaveMonthAsync(s.Apartment.Id,
            Request(10, 2026, (foreignFlat.Id, 0m, 10m)), CancellationToken.None));
    }

    [Fact]
    public async Task Tanker_lines_are_created_updated_and_deleted()
    {
        var (s, service) = Setup();
        var request = new SaveMonthlyWaterRequest
        {
            Month = 10, Year = 2026,
            Tankers = [new() { TankerCount = 2, PricePerTanker = 1_000m }, new() { TankerCount = 1, PricePerTanker = 1_500m }]
        };
        var first = await service.SaveMonthAsync(s.Apartment.Id, request, CancellationToken.None);
        Assert.Equal(3_500m, first.TotalCost);

        var second = await service.SaveMonthAsync(s.Apartment.Id, new SaveMonthlyWaterRequest
        {
            Month = 10, Year = 2026,
            Tankers = [new() { Id = first.Tankers[0].Id, TankerCount = 3, PricePerTanker = 1_000m }],
            DeletedTankerIds = [first.Tankers[1].Id]
        }, CancellationToken.None);

        Assert.Single(second.Tankers);
        Assert.Equal(3_000m, second.TotalCost);
    }

    [Fact]
    public async Task Ledger_statement_and_payments_include_the_water_charge()
    {
        var (s, _) = Setup();
        s.Common("Security", 3_000m, 10, 2026)                      // ₹1,000 each
            .Tankers(10, 1_200m, 10, 2026)                          // ₹12,000
            .Meter(0, 1_000m, 11_000m, 10, 2026)                    // 10,000 L → ₹4,000
            .Meter(1, 500m, 15_500m, 10, 2026)                      // 15,000 L → ₹6,000
            .Meter(2, 0m, 5_000m, 10, 2026);                        //  5,000 L → ₹2,000
        var ledgerService = new LedgerService(s.Db);

        var ledger = await ledgerService.GetApartmentLedgerAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Equal(12_000m, ledger.TotalWater);
        Assert.Equal(15_000m, ledger.GrandTotal);
        Assert.Equal([5_000m, 7_000m, 3_000m], ledger.Flats.Select(f => f.TotalDue));
        Assert.Equal(10_000m, ledger.Flats[0].WaterLiters);

        var statement = await ledgerService.GetFlatLedgerAsync(s.Flats[0].Id, 10, 2026, CancellationToken.None);
        Assert.Equal((1_000m, 11_000m, 4_000m), (statement.Water.OpeningReading!.Value, statement.Water.ClosingReading!.Value, statement.Water.Charge));
        Assert.Equal("₹12,000.00 × (10,000 L ÷ 30,000 L) = ₹4,000.00", statement.Water.Text);
        Assert.Equal(5_000m, statement.TotalPayable);

        var clock = new FakeClock(new DateOnly(2026, 11, 15));
        var payments = new PaymentService(s.Db, ledgerService, new PaymentRequestValidator(clock));
        var month = await payments.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Equal(15_000m, month.TotalDue);
    }

    [Fact]
    public async Task Water_only_month_starts_the_payment_history()
    {
        var (s, _) = Setup();
        s.Tankers(1, 900m, 9, 2026).Meter(0, 0m, 300m, 9, 2026).Common("Security", 3_000m, 10, 2026);

        var positions = await new LedgerService(s.Db).GetAccountPositionsAsync(s.Apartment.Id, null, CancellationToken.None);

        var october = positions.Single(p => p.FlatNumber == "101" && p.Period.Month == 10).Position;
        Assert.Equal(900m, october.PreviousArrears); // unpaid September water carried in
    }
}
