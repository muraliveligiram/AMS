using System.Globalization;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ApartmentLedger.Infrastructure.Reports;

/// <summary>Colours, table cell styles and formatting shared by the PDF reports.</summary>
internal static class PdfKit
{
    public const string Brand = "#456b55";
    public const string BrandTint = "#f5f8f5";
    public const string Muted = "#6b7770";
    public const string Border = "#dfe6e0";
    public const string Due = "#a24f44";

    private static readonly CultureInfo IndianCulture = CreateIndianCulture();

    /// <summary>Call before generating any document. Community licence: free under USD 1M annual revenue.</summary>
    public static void EnsureLicense() => QuestPDF.Settings.License = LicenseType.Community;

    public static string Period(int month, int year) =>
        new DateTime(year, month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date) => date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>₹1,23,456.00 – Indian digit grouping, independent of the server's ICU data.</summary>
    public static string Inr(decimal amount) => "₹" + amount.ToString("#,##0.00", IndianCulture);

    public static IContainer SectionTitle(IContainer c) =>
        c.PaddingBottom(6).DefaultTextStyle(t => t.FontSize(11).Bold().FontColor(Brand));

    public static IContainer HeadCell(IContainer c) =>
        c.BorderBottom(1).BorderColor(Border).PaddingVertical(4).DefaultTextStyle(t => t.FontSize(8).Bold().FontColor(Muted));

    public static IContainer BodyCell(IContainer c) => c.BorderBottom(0.5f).BorderColor(Border).PaddingVertical(4);

    public static IContainer FootCell(IContainer c) => c.PaddingVertical(5).DefaultTextStyle(t => t.Bold());

    public static string StatusLabel(PaymentStatus status) => status switch
    {
        PaymentStatus.Paid => "Paid",
        PaymentStatus.Overpaid => "Paid + extra",
        PaymentStatus.Partial => "Partially paid",
        PaymentStatus.Unpaid => "Unpaid",
        _ => "No dues",
    };

    public static string ModeLabel(PaymentMode mode) => mode switch
    {
        PaymentMode.Upi => "UPI",
        PaymentMode.BankTransfer => "Bank transfer",
        _ => mode.ToString(),
    };

    /// <summary>Footer with "Generated on …" on the left and page numbers on the right.</summary>
    public static void Footer(IContainer container, string left) =>
        container.BorderTop(0.5f).BorderColor(Border).PaddingTop(6).Row(row =>
        {
            row.RelativeItem().Text(left).FontSize(8).FontColor(Muted);
            row.AutoItem().Text(t =>
            {
                t.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                t.Span("Page ");
                t.CurrentPageNumber();
                t.Span(" of ");
                t.TotalPages();
            });
        });

    private static CultureInfo CreateIndianCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSizes = [3, 2];
        return culture;
    }
}
