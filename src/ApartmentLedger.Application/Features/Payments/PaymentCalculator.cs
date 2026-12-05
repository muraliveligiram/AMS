namespace ApartmentLedger.Application.Features.Payments;

public enum PaymentStatus
{
    /// <summary>Nothing payable (no arrears, no dues) and nothing paid.</summary>
    NoDues,
    Unpaid,
    Partial,
    Paid,
    /// <summary>Paid more than payable (arrears + month's due) – the extra goes to the apartment spare fund.</summary>
    Overpaid
}

/// <param name="PreviousArrears">Unpaid balance carried in from earlier months.</param>
/// <param name="TotalDue">This month's charges only.</param>
/// <param name="TotalPayable">Arrears + this month's charges.</param>
/// <param name="BalanceDue">Still owed after this month's payments (never negative) – carried to the next month.</param>
/// <param name="ExtraAmount">Paid above the total payable; credited to the apartment's spare fund (never negative).</param>
public sealed record PaymentPosition(
    decimal PreviousArrears, decimal TotalDue, decimal TotalPayable,
    decimal AmountPaid, decimal BalanceDue, decimal ExtraAmount, PaymentStatus Status);

/// <summary>Pure settlement rules for one flat.</summary>
public static class PaymentCalculator
{
    /// <summary>Settles a month on its own (no arrears carried in).</summary>
    public static PaymentPosition Settle(decimal totalDue, decimal amountPaid) => Settle(0m, totalDue, amountPaid);

    /// <summary>
    /// Settles a month including arrears from earlier months. Payments clear the arrears first, then the
    /// month's due; only what is left after both counts as extra.
    /// </summary>
    public static PaymentPosition Settle(decimal previousArrears, decimal totalDue, decimal amountPaid)
    {
        if (previousArrears < 0) throw new ArgumentOutOfRangeException(nameof(previousArrears), "Arrears cannot be negative.");
        if (totalDue < 0) throw new ArgumentOutOfRangeException(nameof(totalDue), "Total due cannot be negative.");
        if (amountPaid < 0) throw new ArgumentOutOfRangeException(nameof(amountPaid), "Amount paid cannot be negative.");

        var payable = previousArrears + totalDue;
        var balance = Math.Max(0m, payable - amountPaid);
        var extra = Math.Max(0m, amountPaid - payable);
        var status = (payable, amountPaid) switch
        {
            (0m, 0m) => PaymentStatus.NoDues,
            (_, 0m) => PaymentStatus.Unpaid,
            _ when extra > 0 => PaymentStatus.Overpaid,
            _ when balance == 0 => PaymentStatus.Paid,
            _ => PaymentStatus.Partial
        };
        return new PaymentPosition(previousArrears, totalDue, payable, amountPaid, balance, extra, status);
    }

    /// <summary>
    /// Settles consecutive months (oldest first) for one flat: each month's unpaid balance becomes the
    /// next month's arrears. Overpayments are not carried forward – they go to the spare fund.
    /// </summary>
    public static IReadOnlyList<PaymentPosition> SettleRunning(IEnumerable<(decimal Due, decimal Paid)> months)
    {
        var result = new List<PaymentPosition>();
        var arrears = 0m;
        foreach (var (due, paid) in months)
        {
            var position = Settle(arrears, due, paid);
            result.Add(position);
            arrears = position.BalanceDue;
        }
        return result;
    }
}
