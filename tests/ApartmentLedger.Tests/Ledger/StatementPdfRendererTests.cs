using System.Text;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Reports;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Ledger;

public class StatementPdfRendererTests
{
    internal static FlatLedgerDto SampleStatement(string flatNumber = "101") => new(
        FlatId: 1, FlatNumber: flatNumber, ApartmentId: 1, ApartmentName: "Green Meadows Residency", OwnerName: "Ravi Kumar",
        Month: 10, Year: 2026,
        TotalCommonExpense: 81_234.50m,
        CategoryBreakdown: [new(1, "Security", 45_000m, 2), new(2, "Electricity", 36_234.50m, 1)],
        ShareFormula: new(SplitMethod.Equal, 81_234.50m, 6, 1000, 6000, 13_539.10m, 0.10m,
            "₹81,234.50 ÷ 6 flats = ₹13,539.00 + ₹0.10 rounding adjustment = ₹13,539.10", IsExcluded: false),
        CommonShare: 13_539.10m,
        FlatExpenses: [new(1, 3, "Repairs", 1_200m, "Kitchen tap replaced")],
        FlatSpecificTotal: 1_200m,
        Water: new(OpeningReading: 12_000m, ClosingReading: 13_250m, Liters: 1_250m, Charge: 500m, RoundingAdjustment: 0,
            TankerCount: 10, TotalCost: 12_000m, TotalLiters: 30_000m, RatePerLiter: 0.4m,
            Text: "₹12,000.00 × (1,250 L ÷ 30,000 L) = ₹500.00"),
        TotalPayable: 15_239.10m,
        Payment: new(PreviousArrears: 500m, TotalPayable: 15_739.10m, AmountPaid: 10_000m, BalanceDue: 5_239.10m, ExtraAmount: 0,
            Status: PaymentStatus.Partial,
            Payments: [new(1, 10_000m, new DateOnly(2026, 11, 5), PaymentMode.Upi, "UTR123")]));

    [Fact]
    public void Renders_a_pdf_document()
    {
        var renderer = new StatementPdfRenderer(new FakeClock(new DateOnly(2026, 11, 29)));

        var bytes = renderer.Render(SampleStatement());

        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Renders_a_statement_with_no_expenses_or_payments()
    {
        var renderer = new StatementPdfRenderer(new FakeClock(new DateOnly(2026, 11, 29)));
        var empty = SampleStatement() with
        {
            OwnerName = null, TotalCommonExpense = 0, CategoryBreakdown = [], FlatExpenses = [], FlatSpecificTotal = 0,
            CommonShare = 0, TotalPayable = 0, Water = new(null, null, null, 0, 0, 0, 0, 0, null, null),
            Payment = new(0, 0, 0, 0, 0, PaymentStatus.NoDues, []),
        };

        Assert.Equal("%PDF", Encoding.ASCII.GetString(renderer.Render(empty), 0, 4));
    }

    [Theory]
    [InlineData("101", "Statement-Flat-101-2026-10.pdf")]
    [InlineData("A/12 B", "Statement-Flat-A-12-B-2026-10.pdf")]
    public void File_name_contains_flat_number_and_month(string flatNumber, string expected) =>
        Assert.Equal(expected, StatementFileName.For(SampleStatement(flatNumber)));
}
