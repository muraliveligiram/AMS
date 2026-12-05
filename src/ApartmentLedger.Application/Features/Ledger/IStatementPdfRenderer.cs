namespace ApartmentLedger.Application.Features.Ledger;

/// <summary>Renders a flat's monthly statement as a PDF document.</summary>
public interface IStatementPdfRenderer
{
    byte[] Render(FlatLedgerDto ledger);
}

public static class StatementFileName
{
    /// <summary>e.g. <c>Statement-Flat-101-2026-10.pdf</c>.</summary>
    public static string For(FlatLedgerDto ledger)
    {
        var flat = new string(ledger.FlatNumber.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        return $"Statement-Flat-{flat}-{ledger.Year:D4}-{ledger.Month:D2}.pdf";
    }
}
