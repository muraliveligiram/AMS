using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.ApartmentExpenses;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Tests.TestSupport;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Tests.Services;

public class PaymentCalculatorTests
{
    [Theory]
    [InlineData(1000, 0, 1000, 0, PaymentStatus.Unpaid)]
    [InlineData(1000, 400, 600, 0, PaymentStatus.Partial)]
    [InlineData(1000, 1000, 0, 0, PaymentStatus.Paid)]
    [InlineData(1000, 1250.50, 0, 250.50, PaymentStatus.Overpaid)]
    [InlineData(0, 0, 0, 0, PaymentStatus.NoDues)]
    [InlineData(0, 300, 0, 300, PaymentStatus.Overpaid)]
    public void Settle_splits_payment_into_balance_and_extra(double due, double paid, double balance, double extra, PaymentStatus status)
    {
        var p = PaymentCalculator.Settle((decimal)due, (decimal)paid);

        Assert.Equal((decimal)balance, p.BalanceDue);
        Assert.Equal((decimal)extra, p.ExtraAmount);
        Assert.Equal(status, p.Status);
    }

    [Theory]
    [InlineData(2000, 5000, 0, 7000, 0, PaymentStatus.Unpaid)]
    [InlineData(2000, 5000, 3000, 4000, 0, PaymentStatus.Partial)]
    [InlineData(2000, 5000, 7000, 0, 0, PaymentStatus.Paid)]
    [InlineData(2000, 5000, 7500, 0, 500, PaymentStatus.Overpaid)]
    [InlineData(2000, 0, 2000, 0, 0, PaymentStatus.Paid)]
    public void Settle_clears_arrears_before_counting_extra(double arrears, double due, double paid, double balance, double extra, PaymentStatus status)
    {
        var p = PaymentCalculator.Settle((decimal)arrears, (decimal)due, (decimal)paid);

        Assert.Equal((decimal)(arrears + due), p.TotalPayable);
        Assert.Equal((decimal)balance, p.BalanceDue);
        Assert.Equal((decimal)extra, p.ExtraAmount);
        Assert.Equal(status, p.Status);
    }

    [Fact]
    public void SettleRunning_carries_unpaid_balance_and_drops_overpayments()
    {
        var months = PaymentCalculator.SettleRunning([
            (5000m, 3000m),   // partial → 2,000 carried
            (5000m, 0m),      // skipped → 7,000 carried
            (5000m, 0m),      // skipped → 12,000 carried
            (5000m, 18000m),  // lump sum: clears 12,000 + 5,000, 1,000 extra
            (5000m, 0m)       // extra was not carried as credit
        ]);

        Assert.Equal([0m, 2000m, 7000m, 12000m, 0m], months.Select(m => m.PreviousArrears));
        Assert.Equal([2000m, 7000m, 12000m, 0m, 5000m], months.Select(m => m.BalanceDue));
        Assert.Equal(1000m, months[3].ExtraAmount);
        Assert.Equal(PaymentStatus.Overpaid, months[3].Status);
    }

    [Fact]
    public void Negative_values_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PaymentCalculator.Settle(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PaymentCalculator.Settle(0, -1));
    }
}

public class PaymentServiceTests
{
    private static readonly FakeClock Clock = new(new DateOnly(2026, 11, 15));

    // 3 flats, ₹30,000 common → ₹10,000 each; flat 0 also has a ₹500 charge → due ₹10,500.
    private static (Scenario S, PaymentService Service) Setup()
    {
        var db = TestDb.Create(Clock);
        var s = Scenario.Create(db, SplitMethod.Equal, ("101", 1, 1000), ("102", 1, 1000), ("103", 1, 1000))
            .Common("Security", 30_000m, 10, 2026)
            .FlatCharge(0, "Misc", 500m, 10, 2026, "Parking");
        return (s, new PaymentService(db, new LedgerService(db), new PaymentRequestValidator(Clock)));
    }

    private static PaymentRequest Pay(decimal amount, int month = 10, int year = 2026) =>
        new() { Month = month, Year = year, Amount = amount, PaidOn = new DateOnly(2026, 11, 3), Mode = PaymentMode.Upi };

    [Fact]
    public async Task Month_view_shows_due_paid_balance_and_status_per_flat()
    {
        var (s, service) = Setup();
        await service.CreateAsync(s.Flats[0].Id, Pay(10_500m), CancellationToken.None);  // exact
        await service.CreateAsync(s.Flats[1].Id, Pay(4_000m), CancellationToken.None);   // partial

        var month = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);

        var r101 = month.Flats.Single(f => f.FlatNumber == "101");
        Assert.Equal((10_500m, 10_500m, 0m, PaymentStatus.Paid), (r101.TotalDue, r101.AmountPaid, r101.BalanceDue, r101.Status));
        var r102 = month.Flats.Single(f => f.FlatNumber == "102");
        Assert.Equal((6_000m, PaymentStatus.Partial), (r102.BalanceDue, r102.Status));
        Assert.Equal(PaymentStatus.Unpaid, month.Flats.Single(f => f.FlatNumber == "103").Status);

        Assert.Equal(30_500m, month.TotalDue);
        Assert.Equal(14_500m, month.TotalCollected);
        Assert.Equal(16_000m, month.TotalOutstanding);
        Assert.Equal((1, 1, 1), (month.FlatsPaid, month.FlatsPartial, month.FlatsUnpaid));
    }

    [Fact]
    public async Task Overpayment_goes_to_the_spare_fund()
    {
        var (s, service) = Setup();
        await service.CreateAsync(s.Flats[1].Id, Pay(6_000m), CancellationToken.None);
        await service.CreateAsync(s.Flats[1].Id, Pay(4_750m), CancellationToken.None); // instalments: 10,750 vs 10,000 due

        var month = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        var row = month.Flats.Single(f => f.FlatNumber == "102");

        Assert.Equal(PaymentStatus.Overpaid, row.Status);
        Assert.Equal(0m, row.BalanceDue);
        Assert.Equal(750m, row.ExtraAmount);
        Assert.Equal(2, row.Payments.Count);
        Assert.Equal(750m, month.ExtraToSpareFund);
        Assert.Equal(750m, month.SpareFundBalance);
    }

    [Fact]
    public async Task Spare_fund_accumulates_across_months()
    {
        var (s, service) = Setup();
        s.Common("Security", 30_000m, 9, 2026);
        await service.CreateAsync(s.Flats[0].Id, Pay(10_200m, month: 9), CancellationToken.None);   // +200 in Sep
        await service.CreateAsync(s.Flats[1].Id, Pay(10_000m, month: 9), CancellationToken.None);   // Sep settled
        await service.CreateAsync(s.Flats[2].Id, Pay(10_000m, month: 9), CancellationToken.None);   // Sep settled
        await service.CreateAsync(s.Flats[2].Id, Pay(10_100m), CancellationToken.None);             // +100 in Oct
        await service.CreateAsync(s.Flats[1].Id, Pay(9_000m), CancellationToken.None);              // partial, no extra

        var fund = await service.GetSpareFundAsync(s.Apartment.Id, CancellationToken.None);

        Assert.Equal(300m, fund.Balance);
        Assert.Equal(2, fund.Entries.Count);
        Assert.Equal((10, "103", 100m), (fund.Entries[0].Month, fund.Entries[0].FlatNumber, fund.Entries[0].ExtraAmount));
        Assert.Equal((9, "101", 200m), (fund.Entries[1].Month, fund.Entries[1].FlatNumber, fund.Entries[1].ExtraAmount));

        var october = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Equal(100m, october.ExtraToSpareFund);
        Assert.Equal(300m, october.SpareFundBalance);
    }

    [Fact]
    public async Task Unpaid_balance_is_carried_into_later_months_as_arrears()
    {
        var (s, service) = Setup();
        s.Common("Security", 30_000m, 8, 2026).Common("Security", 30_000m, 9, 2026);
        await service.CreateAsync(s.Flats[1].Id, Pay(4_000m, month: 8), CancellationToken.None); // Aug: 6,000 short, Sep: nothing paid

        var october = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        var r102 = october.Flats.Single(f => f.FlatNumber == "102");

        Assert.Equal((16_000m, 10_000m, 26_000m, 26_000m, PaymentStatus.Unpaid),
            (r102.PreviousArrears, r102.TotalDue, r102.TotalPayable, r102.BalanceDue, r102.Status));
        Assert.Equal(20_000m + 20_000m + 16_000m, october.TotalPreviousArrears); // 101 & 103 owe Aug+Sep, 102 owes 16,000
        Assert.Equal(october.TotalPreviousArrears + october.TotalDue, october.TotalPayable);
    }

    [Fact]
    public async Task Late_lump_sum_clears_old_arrears_and_only_the_remainder_is_extra()
    {
        var (s, service) = Setup();
        s.Common("Security", 30_000m, 9, 2026);
        await service.CreateAsync(s.Flats[1].Id, Pay(25_000m), CancellationToken.None); // Oct: 10,000 Sep arrears + 10,000 due → 5,000 extra

        var october = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        var r102 = october.Flats.Single(f => f.FlatNumber == "102");

        Assert.Equal((10_000m, 0m, 5_000m, PaymentStatus.Overpaid), (r102.PreviousArrears, r102.BalanceDue, r102.ExtraAmount, r102.Status));
        Assert.Equal(5_000m, (await service.GetSpareFundAsync(s.Apartment.Id, CancellationToken.None)).Balance);
    }

    [Fact]
    public async Task Owner_statement_shows_arrears_carried_in()
    {
        var (s, service) = Setup();
        s.Common("Security", 30_000m, 9, 2026);
        await service.CreateAsync(s.Flats[0].Id, Pay(7_000m, month: 9), CancellationToken.None); // 3,000 short in Sep
        await service.CreateAsync(s.Flats[0].Id, Pay(5_000m), CancellationToken.None);

        var statement = await new LedgerService(s.Db).GetFlatLedgerAsync(s.Flats[0].Id, 10, 2026, CancellationToken.None);

        Assert.Equal(3_000m, statement.Payment.PreviousArrears);
        Assert.Equal(13_500m, statement.Payment.TotalPayable);
        Assert.Equal(8_500m, statement.Payment.BalanceDue);
        Assert.Equal(PaymentStatus.Partial, statement.Payment.Status);
    }

    [Fact]
    public async Task Extra_is_recalculated_when_expenses_change_after_payment()
    {
        var (s, service) = Setup();
        await service.CreateAsync(s.Flats[1].Id, Pay(10_000m), CancellationToken.None); // exact

        // Admin corrects the month's security bill from ₹30,000 to ₹27,000 → dues drop to ₹9,000 each.
        var expenses = new ApartmentExpenseService(s.Db, new ApartmentExpenseRequestValidator(), new SaveMonthlyExpensesRequestValidator());
        var month = await expenses.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        var security = month.Items.Single(i => i.CategoryName == "Security");
        await expenses.SaveMonthAsync(s.Apartment.Id, new SaveMonthlyExpensesRequest
        {
            Month = 10, Year = 2026,
            Items = [new() { Id = security.Id, CategoryId = security.CategoryId, Amount = 27_000m }]
        }, CancellationToken.None);

        var after = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Equal(1_000m, after.Flats.Single(f => f.FlatNumber == "102").ExtraAmount);
        Assert.Equal(1_000m, after.SpareFundBalance);
    }

    [Fact]
    public async Task Deleted_payment_is_soft_deleted_and_no_longer_counted()
    {
        var (s, service) = Setup();
        var payment = await service.CreateAsync(s.Flats[2].Id, Pay(12_000m), CancellationToken.None);

        await service.DeleteAsync(s.Flats[2].Id, payment.Id, CancellationToken.None);

        var month = await service.GetMonthAsync(s.Apartment.Id, 10, 2026, CancellationToken.None);
        Assert.Equal(PaymentStatus.Unpaid, month.Flats.Single(f => f.FlatNumber == "103").Status);
        Assert.Equal(0m, month.SpareFundBalance);
        Assert.True((await s.Db.Payments.IgnoreQueryFilters().SingleAsync(p => p.Id == payment.Id)).IsDeleted);
    }

    [Fact]
    public async Task Payment_is_scoped_to_its_flat()
    {
        var (s, service) = Setup();
        var payment = await service.CreateAsync(s.Flats[0].Id, Pay(100m), CancellationToken.None);

        await Assert.ThrowsAsync<NotFoundException>(() => service.DeleteAsync(s.Flats[1].Id, payment.Id, CancellationToken.None));
        await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(999, Pay(100m), CancellationToken.None));
    }

    [Theory]
    [InlineData(0, 10, 2026, 3)]          // zero amount
    [InlineData(100, 12, 2026, 3)]        // future month (today is 15 Nov 2026)
    [InlineData(100, 10, 2026, 20)]       // future payment date (20 Nov)
    public async Task Invalid_payments_are_rejected(decimal amount, int month, int year, int paidDay)
    {
        var (s, service) = Setup();
        var request = new PaymentRequest { Month = month, Year = year, Amount = amount, PaidOn = new DateOnly(2026, 11, paidDay) };

        await Assert.ThrowsAsync<ValidationException>(() => service.CreateAsync(s.Flats[0].Id, request, CancellationToken.None));
    }

    [Fact]
    public async Task Owner_statement_includes_payment_position()
    {
        var (s, service) = Setup();
        await service.CreateAsync(s.Flats[0].Id, Pay(11_000m), CancellationToken.None);

        var statement = await new LedgerService(s.Db).GetFlatLedgerAsync(s.Flats[0].Id, 10, 2026, CancellationToken.None);

        Assert.Equal(11_000m, statement.Payment.AmountPaid);
        Assert.Equal(0m, statement.Payment.BalanceDue);
        Assert.Equal(500m, statement.Payment.ExtraAmount);
        Assert.Equal(PaymentStatus.Overpaid, statement.Payment.Status);
        Assert.Single(statement.Payment.Payments);
    }
}
