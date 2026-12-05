using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Payments;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ApartmentLedger.Infrastructure.Reports.PdfKit;

namespace ApartmentLedger.Infrastructure.Reports;

/// <summary>
/// Renders <see cref="MonthlyPaymentsDto"/> as a landscape A4 collections report: summary figures,
/// every flat's position for the month, and each payment received. No calculation happens here.
/// </summary>
public sealed class PaymentsPdfRenderer(IDateTimeProvider clock) : IPaymentsPdfRenderer
{
    public byte[] Render(MonthlyPaymentsDto data)
    {
        EnsureLicense();
        var period = Period(data.Month, data.Year);
        var generatedOn = Date(clock.Today);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9).FontColor("#23332b"));

            page.Header().BorderBottom(1.5f).BorderColor(Brand).PaddingBottom(8).Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(data.ApartmentName).FontSize(16).Bold().FontColor(Brand);
                    col.Item().Text("Monthly collections report").FontSize(10).FontColor(Muted);
                });
                row.AutoItem().AlignRight().AlignBottom().Text(period).FontSize(14).Bold();
            });

            page.Content().PaddingVertical(14).Column(col =>
            {
                col.Spacing(16);
                col.Item().Element(c => Summary(c, data));
                col.Item().Element(c => FlatTable(c, data, period));
                col.Item().Element(c => PaymentList(c, data, period));
            });

            page.Footer().Element(c => Footer(c, $"Generated on {generatedOn} · {data.ApartmentName} · {period}"));
        })).GeneratePdf();
    }

    private static void Summary(IContainer container, MonthlyPaymentsDto d) =>
        container.Row(row =>
        {
            row.Spacing(10);
            Tile(row, "Total payable", Inr(d.TotalPayable),
                d.TotalPreviousArrears > 0 ? $"{Inr(d.TotalDue)} this month + {Inr(d.TotalPreviousArrears)} arrears" : "This month's charges");
            Tile(row, "Collected", Inr(d.TotalCollected), $"{d.FlatsPaid} paid · {d.FlatsPartial} partial");
            Tile(row, "Outstanding", Inr(d.TotalOutstanding), $"{d.FlatsUnpaid} unpaid · {d.FlatsPartial} partial", d.TotalOutstanding > 0 ? Due : null);
            Tile(row, "Extra this month", Inr(d.ExtraToSpareFund), "Credited to spare fund");
            Tile(row, "Spare fund balance", Inr(d.SpareFundBalance), "All months");
        });

    private static void Tile(RowDescriptor row, string label, string value, string hint, string? valueColor = null) =>
        row.RelativeItem().Background(BrandTint).Border(0.5f).BorderColor(Border).Padding(8).Column(col =>
        {
            col.Item().Text(label.ToUpperInvariant()).FontSize(7).Bold().FontColor(Muted);
            col.Item().PaddingTop(2).Text(value).FontSize(13).Bold().FontColor(valueColor ?? "#23332b");
            col.Item().Text(hint).FontSize(7).FontColor(Muted);
        });

    private static void FlatTable(IContainer container, MonthlyPaymentsDto d, string period) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text($"Collections by flat · {period}");
            if (d.Flats.Count == 0)
            {
                col.Item().Text("No flats in this apartment.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(50);   // flat
                    c.RelativeColumn(2);    // owner
                    c.RelativeColumn();     // arrears
                    c.RelativeColumn();     // this month
                    c.RelativeColumn();     // total payable
                    c.RelativeColumn();     // paid
                    c.RelativeColumn();     // balance
                    c.RelativeColumn();     // extra
                    c.ConstantColumn(72);   // status
                });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Flat");
                    h.Cell().Element(HeadCell).Text("Owner");
                    h.Cell().Element(HeadCell).AlignRight().Text("Arrears");
                    h.Cell().Element(HeadCell).AlignRight().Text("This month");
                    h.Cell().Element(HeadCell).AlignRight().Text("Total payable");
                    h.Cell().Element(HeadCell).AlignRight().Text("Paid");
                    h.Cell().Element(HeadCell).AlignRight().Text("Balance due");
                    h.Cell().Element(HeadCell).AlignRight().Text("Extra → spare");
                    h.Cell().Element(HeadCell).PaddingLeft(10).Text("Status");
                });
                foreach (var r in d.Flats)
                {
                    table.Cell().Element(BodyCell).Text(r.FlatNumber).SemiBold();
                    table.Cell().Element(BodyCell).Text(r.OwnerName ?? "—");
                    table.Cell().Element(BodyCell).AlignRight().Text(r.PreviousArrears > 0 ? Inr(r.PreviousArrears) : "—")
                        .FontColor(r.PreviousArrears > 0 ? Due : Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.TotalDue));
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.TotalPayable)).SemiBold();
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.AmountPaid));
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.BalanceDue)).SemiBold()
                        .FontColor(r.BalanceDue > 0 ? Due : Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(r.ExtraAmount > 0 ? "+" + Inr(r.ExtraAmount) : "—")
                        .FontColor(r.ExtraAmount > 0 ? Brand : Muted);
                    table.Cell().Element(BodyCell).PaddingLeft(10).Text(StatusLabel(r.Status));
                }
                table.Cell().ColumnSpan(2).Element(FootCell).Text("Total");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalPreviousArrears));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalDue));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalPayable));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalCollected));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalOutstanding)).FontColor(d.TotalOutstanding > 0 ? Due : Muted);
                table.Cell().Element(FootCell).AlignRight().Text(d.ExtraToSpareFund > 0 ? "+" + Inr(d.ExtraToSpareFund) : "—");
                table.Cell().Element(FootCell);
            });
        });

    private static void PaymentList(IContainer container, MonthlyPaymentsDto d, string period) =>
        container.Column(col =>
        {
            var payments = d.Flats
                .SelectMany(f => f.Payments.Select(p => (f.FlatNumber, Payment: p)))
                .ToList();

            col.Item().Element(SectionTitle).Text($"Payments received for {period}");
            if (payments.Count == 0)
            {
                col.Item().Text($"No payments recorded for {period}.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(50);   // flat
                    c.ConstantColumn(80);   // date
                    c.ConstantColumn(80);   // mode
                    c.RelativeColumn(2);    // reference
                    c.RelativeColumn(3);    // notes
                    c.ConstantColumn(90);   // amount
                });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Flat");
                    h.Cell().Element(HeadCell).Text("Date");
                    h.Cell().Element(HeadCell).Text("Mode");
                    h.Cell().Element(HeadCell).Text("Reference");
                    h.Cell().Element(HeadCell).Text("Notes");
                    h.Cell().Element(HeadCell).AlignRight().Text("Amount");
                });
                foreach (var (flat, p) in payments)
                {
                    table.Cell().Element(BodyCell).Text(flat).SemiBold();
                    table.Cell().Element(BodyCell).Text(Date(p.PaidOn));
                    table.Cell().Element(BodyCell).Text(ModeLabel(p.Mode));
                    table.Cell().Element(BodyCell).Text(p.Reference ?? "—").FontColor(Muted);
                    table.Cell().Element(BodyCell).Text(p.Notes ?? "").FontColor(Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(p.Amount));
                }
                table.Cell().ColumnSpan(5).Element(FootCell).Text($"Total received ({payments.Count} payment{(payments.Count == 1 ? "" : "s")})");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(payments.Sum(x => x.Payment.Amount)));
            });
        });
}
