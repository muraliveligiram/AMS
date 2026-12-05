namespace ApartmentLedger.Application.Features.Payments;

/// <summary>Renders an apartment's monthly collections (the Payments screen) as a PDF report.</summary>
public interface IPaymentsPdfRenderer
{
    byte[] Render(MonthlyPaymentsDto payments);
}

public static class PaymentsReportFileName
{
    /// <summary>e.g. <c>Payments-Green-Meadows-Residency-2026-10.pdf</c>.</summary>
    public static string For(MonthlyPaymentsDto payments)
    {
        var words = new string(payments.ApartmentName.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var name = string.Join('-', words);
        if (name.Length == 0) name = $"Apartment-{payments.ApartmentId}";
        return $"Payments-{name}-{payments.Year:D4}-{payments.Month:D2}.pdf";
    }
}
