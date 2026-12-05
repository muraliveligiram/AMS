namespace ApartmentLedger.Application.Features.Ledger;

/// <summary>Renders an apartment's monthly ledger (the admin Ledger screen) as a PDF report.</summary>
public interface ILedgerPdfRenderer
{
    byte[] Render(ApartmentLedgerDto ledger);
}

public static class LedgerReportFileName
{
    /// <summary>e.g. <c>Ledger-Green-Meadows-Residency-2026-10.pdf</c>.</summary>
    public static string For(ApartmentLedgerDto ledger)
    {
        var words = new string(ledger.ApartmentName.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var name = string.Join('-', words);
        if (name.Length == 0) name = $"Apartment-{ledger.ApartmentId}";
        return $"Ledger-{name}-{ledger.Year:D4}-{ledger.Month:D2}.pdf";
    }
}
