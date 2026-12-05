using System.Globalization;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ApartmentLedger.Infrastructure.Reports.PdfKit;

namespace ApartmentLedger.Infrastructure.Reports;

/// <summary>
/// Renders <see cref="FlatLedgerDto"/> as an A4 monthly statement. All figures come from the DTO,
/// so the PDF always matches what the owner sees on screen – no calculation happens here.
/// </summary>
public sealed class StatementPdfRenderer(IDateTimeProvider clock) : IStatementPdfRenderer
{
    public byte[] Render(FlatLedgerDto ledger)
    {
        EnsureLicense();
        var period = Period(ledger.Month, ledger.Year);
        var pay = ledger.Payment;
        var generatedOn = Date(clock.Today);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.DefaultTextStyle(t => t.FontSize(10).FontColor("#23332b"));

            page.Header().Element(c => Header(c, ledger, period));

            page.Content().PaddingVertical(16).Column(col =>
            {
                col.Spacing(16);
                col.Item().Element(c => Summary(c, ledger, period));
                col.Item().Element(c => ShareSection(c, ledger));
                col.Item().Element(c => CommonExpenses(c, ledger));
                col.Item().Element(c => FlatCharges(c, ledger));
                if (HasWater(ledger)) col.Item().Element(c => WaterSection(c, ledger));
                col.Item().Element(c => Payments(c, pay, period));
                col.Item().Element(c => Totals(c, ledger));
            });

            page.Footer().Element(c => Footer(c, $"Generated on {generatedOn} · {ledger.ApartmentName}"));
        })).GeneratePdf();
    }

    private static void Header(IContainer container, FlatLedgerDto ledger, string period) =>
        container.BorderBottom(1.5f).BorderColor(Brand).PaddingBottom(10).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(ledger.ApartmentName).FontSize(16).Bold().FontColor(Brand);
                col.Item().Text("Monthly maintenance statement").FontSize(10).FontColor(Muted);
            });
            row.ConstantItem(200).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text($"Flat {ledger.FlatNumber}").FontSize(16).Bold();
                col.Item().AlignRight().Text(ledger.OwnerName ?? "No owner assigned").FontSize(10);
                col.Item().AlignRight().Text(period).FontSize(10).FontColor(Muted);
            });
        });

    private static void Summary(IContainer container, FlatLedgerDto ledger, string period)
    {
        var pay = ledger.Payment;
        container.Background(Brand).Padding(14).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text($"TOTAL AMOUNT PAYABLE · {period.ToUpperInvariant()}").FontSize(8).Bold().FontColor("#e0ebe2");
                col.Item().PaddingTop(4).Text(Inr(pay.TotalPayable)).FontSize(22).Bold().FontColor(Colors.White);
                if (pay.PreviousArrears > 0)
                    col.Item().Text($"{Inr(ledger.TotalPayable)} this month + {Inr(pay.PreviousArrears)} arrears from earlier months")
                        .FontSize(9).FontColor("#e0ebe2");
            });
            row.ConstantItem(160).AlignRight().AlignMiddle().Column(col =>
            {
                col.Item().AlignRight().Text(StatusLabel(pay.Status)).FontSize(11).Bold().FontColor(Colors.White);
                col.Item().AlignRight().Text(pay.BalanceDue > 0 ? $"Balance due {Inr(pay.BalanceDue)}" : "No balance due")
                    .FontSize(9).FontColor("#e0ebe2");
            });
        });
    }

    private static void ShareSection(IContainer container, FlatLedgerDto ledger) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text("How your share is calculated");
            if (ledger.TotalCommonExpense == 0)
            {
                col.Item().Text("No common expenses were recorded for this month.").FontColor(Muted);
                return;
            }
            col.Item().Background(BrandTint).Padding(8).Text(ledger.ShareFormula.Text).SemiBold();
            col.Item().PaddingTop(4).Text(ledger.ShareFormula.IsExcluded
                ? "This flat had no owner this month and is set to be excluded from common expenses while unassigned."
                : ledger.ShareFormula.SplitMethod == SplitMethod.Equal
                    ? "Common expenses are split equally between the flats sharing them this month."
                    : "Common expenses are split in proportion to the area of each flat sharing them this month.").FontSize(9).FontColor(Muted);
        });

    private static void CommonExpenses(IContainer container, FlatLedgerDto ledger) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text("Apartment common expenses");
            if (ledger.CategoryBreakdown.Count == 0)
            {
                col.Item().Text("No common expenses recorded for this month.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(60); c.ConstantColumn(110); });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Category");
                    h.Cell().Element(HeadCell).AlignRight().Text("Share");
                    h.Cell().Element(HeadCell).AlignRight().Text("Amount");
                });
                foreach (var c in ledger.CategoryBreakdown)
                {
                    table.Cell().Element(BodyCell).Text(c.ItemCount > 1 ? $"{c.CategoryName} ({c.ItemCount} items)" : c.CategoryName);
                    table.Cell().Element(BodyCell).AlignRight().Text((c.Amount / ledger.TotalCommonExpense * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%").FontColor(Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(c.Amount));
                }
                table.Cell().ColumnSpan(2).Element(FootCell).Text("Total common expenses");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(ledger.TotalCommonExpense));
            });
        });

    private static void FlatCharges(IContainer container, FlatLedgerDto ledger) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text($"Flat-specific charges · Flat {ledger.FlatNumber}");
            if (ledger.FlatExpenses.Count == 0)
            {
                col.Item().Text("No flat-specific charges this month.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(); c.ConstantColumn(110); });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Item");
                    h.Cell().Element(HeadCell).AlignRight().Text("Amount");
                });
                foreach (var e in ledger.FlatExpenses)
                {
                    table.Cell().Element(BodyCell).Text(t =>
                    {
                        t.Line(e.CategoryName);
                        if (!string.IsNullOrWhiteSpace(e.Description)) t.Span(e.Description).FontSize(8).FontColor(Muted);
                    });
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(e.Amount));
                }
                table.Cell().Element(FootCell).Text("Total");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(ledger.FlatSpecificTotal));
            });
        });

    private static bool HasWater(FlatLedgerDto ledger) =>
        ledger.Water.TotalCost > 0 || ledger.Water.OpeningReading is not null || ledger.Water.Charge != 0;

    private static void WaterSection(IContainer container, FlatLedgerDto ledger) =>
        container.Column(col =>
        {
            var w = ledger.Water;
            col.Item().Element(SectionTitle).Text($"Water usage · Flat {ledger.FlatNumber}");
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).AlignRight().Text("Opening reading");
                    h.Cell().Element(HeadCell).AlignRight().Text("Closing reading");
                    h.Cell().Element(HeadCell).AlignRight().Text("Liters used");
                    h.Cell().Element(HeadCell).AlignRight().Text("Water charge");
                });
                table.Cell().Element(BodyCell).AlignRight().Text(Liters(w.OpeningReading));
                table.Cell().Element(BodyCell).AlignRight().Text(Liters(w.ClosingReading));
                table.Cell().Element(BodyCell).AlignRight().Text(Liters(w.Liters));
                table.Cell().Element(BodyCell).AlignRight().Text(Inr(w.Charge)).SemiBold();
            });
            if (w.Text is not null)
                col.Item().PaddingTop(6).Background(BrandTint).Padding(8).Text(w.Text).SemiBold();
            col.Item().PaddingTop(4).Text(w.RatePerLiter is { } rate
                    ? $"{w.TankerCount} tanker{(w.TankerCount == 1 ? "" : "s")} cost {Inr(w.TotalCost)} for {Liters(w.TotalLiters)} used by all flats " +
                      $"(≈ ₹{rate.ToString("0.0000", CultureInfo.InvariantCulture)} per liter). Each flat pays for the liters its meter recorded."
                    : w.ClosingReading is null
                        ? "The closing meter reading for this month has not been recorded yet."
                        : "No water consumption was recorded for the apartment this month.")
                .FontSize(9).FontColor(Muted);
        });

    private static string Liters(decimal? liters) =>
        liters is { } l ? l.ToString("#,##0.##", CultureInfo.InvariantCulture) + " L" : "—";

    private static void Payments(IContainer container, FlatPaymentSummaryDto pay, string period) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text("Payments received");
            if (pay.Payments.Count == 0)
            {
                col.Item().Text($"No payments recorded for {period}.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c => { c.ConstantColumn(90); c.ConstantColumn(100); c.RelativeColumn(); c.ConstantColumn(110); });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Date");
                    h.Cell().Element(HeadCell).Text("Mode");
                    h.Cell().Element(HeadCell).Text("Reference");
                    h.Cell().Element(HeadCell).AlignRight().Text("Amount");
                });
                foreach (var p in pay.Payments)
                {
                    table.Cell().Element(BodyCell).Text(Date(p.PaidOn));
                    table.Cell().Element(BodyCell).Text(ModeLabel(p.Mode));
                    table.Cell().Element(BodyCell).Text(p.Reference ?? "—").FontColor(Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(p.Amount));
                }
            });
        });

    private static void Totals(IContainer container, FlatLedgerDto ledger)
    {
        var pay = ledger.Payment;
        container.AlignRight().Width(280).Column(col =>
        {
            col.Item().Element(SectionTitle).Text("Amount payable");
            Line(col, "Share of common expenses", Inr(ledger.CommonShare));
            Line(col, "Flat-specific charges", Inr(ledger.FlatSpecificTotal));
            if (HasWater(ledger)) Line(col, "Water charge", Inr(ledger.Water.Charge));
            if (pay.PreviousArrears > 0) Line(col, "Arrears from earlier months", Inr(pay.PreviousArrears), color: Due);
            Line(col, "Total payable", Inr(pay.TotalPayable), bold: true);
            Line(col, "Paid", "− " + Inr(pay.AmountPaid - pay.ExtraAmount));
            Line(col, "Balance due", Inr(pay.BalanceDue), bold: true, color: pay.BalanceDue > 0 ? Due : null);
            if (pay.ExtraAmount > 0)
                col.Item().PaddingTop(6).Text($"{Inr(pay.ExtraAmount)} paid over the total payable has been credited to the apartment's spare fund.")
                    .FontSize(8).FontColor(Muted);
            if (pay.BalanceDue > 0)
                col.Item().PaddingTop(6).Text($"The unpaid {Inr(pay.BalanceDue)} carries forward to next month.")
                    .FontSize(8).FontColor(Muted);
        });
    }

    private static void Line(ColumnDescriptor col, string label, string value, bool bold = false, string? color = null) =>
        col.Item().BorderBottom(0.5f).BorderColor(Border).PaddingVertical(4).Row(row =>
        {
            var l = row.RelativeItem().Text(label);
            var v = row.AutoItem().Text(value);
            if (bold) { l.Bold(); v.Bold(); }
            if (color is not null) v.FontColor(color);
        });
}
