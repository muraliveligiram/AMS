using System.Text;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;
using ApartmentLedger.Infrastructure.Reports;
using ApartmentLedger.Tests.TestSupport;

namespace ApartmentLedger.Tests.Services;

public class PaymentsPdfRendererTests
{
    private static PaymentDto Pay(int id, int flatId, decimal amount, int day, PaymentMode mode, string? reference = null, string? notes = null) =>
        new(id, flatId, 10, 2026, amount, new DateOnly(2026, 11, day), mode, reference, notes, "admin", DateTime.UtcNow);

    internal static MonthlyPaymentsDto Sample(string apartmentName = "Green Meadows Residency") => new(
        ApartmentId: 1, ApartmentName: apartmentName, Month: 10, Year: 2026,
        TotalPreviousArrears: 500m, TotalDue: 40_000m, TotalPayable: 40_500m, TotalCollected: 31_000m,
        TotalOutstanding: 10_000m, ExtraToSpareFund: 500m, SpareFundBalance: 1_335.92m,
        FlatsPaid: 1, FlatsPartial: 1, FlatsUnpaid: 1,
        Flats:
        [
            new(1, "101", "Ravi Kumar", 0, 13_000m, 13_000m, 13_500m, 0, 500m, PaymentStatus.Overpaid,
                [Pay(1, 1, 13_500m, 3, PaymentMode.Upi, "UTR123")]),
            new(2, "102", "Priya", 500m, 14_000m, 14_500m, 17_500m - 13_000m, 10_000m, 0, PaymentStatus.Partial,
                [Pay(2, 2, 2_500m, 5, PaymentMode.Cash), Pay(3, 2, 2_000m, 20, PaymentMode.Cheque, "CHQ 0042", "Second instalment")]),
            new(3, "201", null, 0, 13_000m, 13_000m, 13_000m, 0, 0, PaymentStatus.Paid,
                [Pay(4, 3, 13_000m, 7, PaymentMode.BankTransfer)]),
        ]);

    [Fact]
    public void Renders_a_pdf_document()
    {
        var bytes = new PaymentsPdfRenderer(new FakeClock(new DateOnly(2026, 12, 3))).Render(Sample());

        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Renders_a_month_with_no_flats_or_payments()
    {
        var empty = Sample() with { Flats = [], TotalCollected = 0, FlatsPaid = 0, FlatsPartial = 0, FlatsUnpaid = 0 };

        var bytes = new PaymentsPdfRenderer(new FakeClock(new DateOnly(2026, 12, 3))).Render(empty);

        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Theory]
    [InlineData("Green Meadows Residency", "Payments-Green-Meadows-Residency-2026-10.pdf")]
    [InlineData("  Sai Towers (Block A) ", "Payments-Sai-Towers-Block-A-2026-10.pdf")]
    [InlineData("***", "Payments-Apartment-1-2026-10.pdf")]
    public void File_name_contains_apartment_and_month(string apartmentName, string expected) =>
        Assert.Equal(expected, PaymentsReportFileName.For(Sample(apartmentName)));
}
