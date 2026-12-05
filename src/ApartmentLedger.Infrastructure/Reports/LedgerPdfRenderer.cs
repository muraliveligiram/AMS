using System.Globalization;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using static ApartmentLedger.Infrastructure.Reports.PdfKit;

namespace ApartmentLedger.Infrastructure.Reports;

/// <summary>
/// Renders <see cref="ApartmentLedgerDto"/> as an A4 report matching the admin Ledger screen: summary figures,
/// what each flat owes, and common expenses by category. No calculation happens here.
/// </summary>
public sealed class LedgerPdfRenderer(IDateTimeProvider clock) : ILedgerPdfRenderer
{
    public byte[] Render(ApartmentLedgerDto data)
    {
        EnsureLicense();
        var period = Period(data.Month, data.Year);
        var generatedOn = Date(clock.Today);

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9).FontColor("#23332b"));

            page.Header().BorderBottom(1.5f).BorderColor(Brand).PaddingBottom(8).Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(data.ApartmentName).FontSize(16).Bold().FontColor(Brand);
                    col.Item().Text("Monthly ledger").FontSize(10).FontColor(Muted);
                });
                row.AutoItem().AlignRight().AlignBottom().Text(period).FontSize(14).Bold();
            });

            page.Content().PaddingVertical(14).Column(col =>
            {
                col.Spacing(16);
                col.Item().Element(c => Summary(c, data));
                col.Item().Element(c => FlatTable(c, data, period));
                col.Item().Element(c => Categories(c, data));
            });

            page.Footer().Element(c => Footer(c, $"Generated on {generatedOn} · {data.ApartmentName} · {period}"));
        })).GeneratePdf();
    }

    private static void Summary(IContainer container, ApartmentLedgerDto d)
    {
        var excluded = d.Flats.Count(f => f.IsExcluded);
        var unassigned = d.Flats.Count(f => f.OwnerName is null);
        var splitHint = d.SplitMethod == SplitMethod.Equal
            ? $"÷ {d.FlatCount} flats = {Inr(d.FlatCount > 0 ? LedgerCalculator.Round(d.TotalCommonExpense / d.FlatCount) : 0)} each"
            : $"Split by area · {d.TotalAreaSqFt.ToString("#,##0.##", CultureInfo.InvariantCulture)} sq ft";
        if (excluded > 0) splitHint += $" · {excluded} excluded";

        container.Row(row =>
        {
            row.Spacing(10);
            Tile(row, "Common expenses", Inr(d.TotalCommonExpense), splitHint);
            Tile(row, "Flat-specific", Inr(d.TotalFlatSpecific), "Charged to individual flats");
            if (HasWater(d))
                Tile(row, "Water", Inr(d.TotalWater), d.Water.RatePerLiter is { } rate
                    ? $"{d.Water.TotalLiters.ToString("#,##0.##", CultureInfo.InvariantCulture)} L · ₹{rate.ToString("0.0000", CultureInfo.InvariantCulture)}/L"
                    : "No consumption recorded");
            Tile(row, "Total to collect", Inr(d.GrandTotal), HasWater(d) ? "Common + flat-specific + water" : "Common + flat-specific");
            Tile(row, "Flats", d.Flats.Count.ToString(CultureInfo.InvariantCulture), $"{unassigned} without owner");
        });
    }

    private static bool HasWater(ApartmentLedgerDto d) => d.Water.TotalCost > 0 || d.TotalWater != 0;

    private static void Tile(RowDescriptor row, string label, string value, string hint) =>
        row.RelativeItem().Background(BrandTint).Border(0.5f).BorderColor(Border).Padding(8).Column(col =>
        {
            col.Item().Text(label.ToUpperInvariant()).FontSize(7).Bold().FontColor(Muted);
            col.Item().PaddingTop(2).Text(value).FontSize(13).Bold();
            col.Item().Text(hint).FontSize(7).FontColor(Muted);
        });

    private static void FlatTable(IContainer container, ApartmentLedgerDto d, string period) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text($"Flat ledger · {period}");
            if (d.Flats.Count == 0)
            {
                col.Item().Text("No flats in this apartment.").FontColor(Muted);
                return;
            }

            var byArea = d.SplitMethod == SplitMethod.ByArea;
            var water = HasWater(d);
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(50);               // flat
                    c.RelativeColumn(2);                // owner
                    if (byArea) c.RelativeColumn();     // area
                    c.RelativeColumn();                 // common share
                    c.RelativeColumn();                 // flat-specific
                    if (water) c.RelativeColumn();      // water
                    c.RelativeColumn();                 // total due
                });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Flat");
                    h.Cell().Element(HeadCell).Text("Owner");
                    if (byArea) h.Cell().Element(HeadCell).AlignRight().Text("Area (sq ft)");
                    h.Cell().Element(HeadCell).AlignRight().Text("Common share");
                    h.Cell().Element(HeadCell).AlignRight().Text("Flat-specific");
                    if (water) h.Cell().Element(HeadCell).AlignRight().Text("Water");
                    h.Cell().Element(HeadCell).AlignRight().Text("Total due");
                });
                foreach (var r in d.Flats)
                {
                    table.Cell().Element(BodyCell).Text(r.FlatNumber).SemiBold();
                    table.Cell().Element(BodyCell).Text(r.OwnerName ?? "Unassigned").FontColor(r.OwnerName is null ? Muted : "#23332b");
                    if (byArea) table.Cell().Element(BodyCell).AlignRight().Text(r.AreaSqFt.ToString("#,##0.##", CultureInfo.InvariantCulture));
                    table.Cell().Element(BodyCell).AlignRight().Text(t =>
                    {
                        if (r.IsExcluded)
                        {
                            t.Span("Excluded† ").FontSize(7).FontColor(Muted);
                            t.Span(Inr(0)).FontColor(Muted);
                        }
                        else
                        {
                            t.Span(Inr(r.CommonShare));
                            if (r.RoundingAdjustment != 0) t.Span("*").FontColor(Due);
                        }
                    });
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.FlatSpecificTotal));
                    if (water)
                        table.Cell().Element(BodyCell).AlignRight().Text(t =>
                        {
                            t.Line(Inr(r.WaterCharge));
                            t.Span(r.WaterLiters is { } l ? l.ToString("#,##0.##", CultureInfo.InvariantCulture) + " L" : "no reading")
                                .FontSize(7).FontColor(Muted);
                        });
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(r.TotalDue)).SemiBold();
                }
                table.Cell().ColumnSpan(byArea ? 3u : 2u).Element(FootCell).Text("Total");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalCommonExpense));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalFlatSpecific));
                if (water) table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalWater));
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.GrandTotal));
            });

            if (d.Flats.Any(f => f.RoundingAdjustment != 0))
                col.Item().PaddingTop(4).Text("* Includes a rounding adjustment so that shares add up exactly to the total.")
                    .FontSize(8).FontColor(Muted);
            if (d.Flats.Any(f => f.IsExcluded))
                col.Item().PaddingTop(2).Text($"† No owner this month and set to be excluded from maintenance while unassigned; " +
                                              $"its share is split across the other {d.FlatCount} flats.")
                    .FontSize(8).FontColor(Muted);
        });

    private static void Categories(IContainer container, ApartmentLedgerDto d) =>
        container.Column(col =>
        {
            col.Item().Element(SectionTitle).Text("Common expenses by category");
            if (d.CategoryBreakdown.Count == 0)
            {
                col.Item().Text("No common expenses recorded for this month.").FontColor(Muted);
                return;
            }
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.RelativeColumn(3);    // category
                    c.ConstantColumn(50);   // items
                    c.ConstantColumn(50);   // share of total
                    c.RelativeColumn();     // amount
                });
                table.Header(h =>
                {
                    h.Cell().Element(HeadCell).Text("Category");
                    h.Cell().Element(HeadCell).AlignRight().Text("Items");
                    h.Cell().Element(HeadCell).AlignRight().Text("%");
                    h.Cell().Element(HeadCell).AlignRight().Text("Amount");
                });
                foreach (var c in d.CategoryBreakdown)
                {
                    table.Cell().Element(BodyCell).Text(c.CategoryName);
                    table.Cell().Element(BodyCell).AlignRight().Text(c.ItemCount.ToString(CultureInfo.InvariantCulture));
                    table.Cell().Element(BodyCell).AlignRight()
                        .Text(d.TotalCommonExpense > 0 ? (c.Amount / d.TotalCommonExpense * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : "—").FontColor(Muted);
                    table.Cell().Element(BodyCell).AlignRight().Text(Inr(c.Amount));
                }
                table.Cell().ColumnSpan(3).Element(FootCell).Text("Total");
                table.Cell().Element(FootCell).AlignRight().Text(Inr(d.TotalCommonExpense));
            });
        });
}
