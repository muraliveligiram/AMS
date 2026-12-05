using System.Text;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Reports;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Ledger;

public class LedgerPdfRendererTests
{
    private static ApartmentLedgerDto Sample(SplitMethod split = SplitMethod.Equal, string apartmentName = "Green Meadows Residency") => new(
        ApartmentId: 1, ApartmentName: apartmentName, SplitMethod: split, Month: 10, Year: 2026,
        FlatCount: 2, TotalAreaSqFt: 2_130m,
        TotalCommonExpense: 10_000m, TotalFlatSpecific: 750m, TotalWater: 1_200m, GrandTotal: 11_950m,
        Water: new(TankerCount: 2, TotalCost: 1_200m, TotalLiters: 30_000m, RatePerLiter: 0.04m, TotalCharged: 1_200m, Unallocated: 0, FlatsMissingReading: 1),
        CategoryBreakdown: [new(1, "Security", 6_000m, 2), new(2, "Electricity", 4_000m, 1)],
        Flats:
        [
            new(1, "101", 1, 1_150m, "Ravi Kumar", 5_000.01m, 0.01m, 500m, 18_000m, 720m, 6_220.01m, false),
            new(2, "102", 1, 980m, "Priya", 4_999.99m, 0m, 0m, 12_000m, 480m, 5_479.99m, false),
            new(3, "201", 2, 1_150m, null, 0m, 0m, 250m, null, 0m, 250m, true),
        ]);

    private static readonly LedgerPdfRenderer Renderer = new(new FakeClock(new DateOnly(2026, 12, 3)));

    [Theory]
    [InlineData(SplitMethod.Equal)]
    [InlineData(SplitMethod.ByArea)]
    public void Renders_a_pdf_document(SplitMethod split)
    {
        var bytes = Renderer.Render(Sample(split));

        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Renders_a_month_with_no_flats_or_expenses()
    {
        var empty = Sample() with { Flats = [], CategoryBreakdown = [], FlatCount = 0, TotalCommonExpense = 0, TotalFlatSpecific = 0, TotalWater = 0, GrandTotal = 0,
            Water = new(0, 0, 0, null, 0, 0, 0) };

        Assert.Equal("%PDF", Encoding.ASCII.GetString(Renderer.Render(empty), 0, 4));
    }

    [Theory]
    [InlineData("Green Meadows Residency", "Ledger-Green-Meadows-Residency-2026-10.pdf")]
    [InlineData("  Sai Towers (Block A) ", "Ledger-Sai-Towers-Block-A-2026-10.pdf")]
    [InlineData("***", "Ledger-Apartment-1-2026-10.pdf")]
    public void File_name_contains_apartment_and_month(string apartmentName, string expected) =>
        Assert.Equal(expected, LedgerReportFileName.For(Sample(apartmentName: apartmentName)));
}
