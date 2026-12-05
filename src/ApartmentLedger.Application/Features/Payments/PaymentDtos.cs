using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Application.Features.Payments;

public sealed record PaymentDto(
    int Id, int FlatId, int Month, int Year, decimal Amount, DateOnly PaidOn, PaymentMode Mode,
    string? Reference, string? Notes, string? CreatedBy, DateTime CreatedAt);

/// <summary>One flat's payment position for a month (including arrears carried in from earlier months).</summary>
public sealed record FlatPaymentRowDto(
    int FlatId, string FlatNumber, string? OwnerName,
    decimal PreviousArrears, decimal TotalDue, decimal TotalPayable, decimal AmountPaid, decimal BalanceDue, decimal ExtraAmount, PaymentStatus Status,
    IReadOnlyList<PaymentDto> Payments);

public sealed record MonthlyPaymentsDto(
    int ApartmentId, string ApartmentName, int Month, int Year,
    /// <summary>Σ arrears carried in from earlier months.</summary>
    decimal TotalPreviousArrears,
    /// <summary>Σ this month's charges.</summary>
    decimal TotalDue,
    /// <summary>Σ arrears + this month's charges.</summary>
    decimal TotalPayable,
    decimal TotalCollected,
    /// <summary>Σ still owed after this month's payments (carried to the next month).</summary>
    decimal TotalOutstanding,
    /// <summary>Extra collected this month (Σ overpayments) – credited to the spare fund.</summary>
    decimal ExtraToSpareFund,
    /// <summary>All-time spare fund balance of the apartment.</summary>
    decimal SpareFundBalance,
    int FlatsPaid, int FlatsPartial, int FlatsUnpaid,
    IReadOnlyList<FlatPaymentRowDto> Flats);

public sealed record SpareFundEntryDto(int Month, int Year, int FlatId, string FlatNumber, decimal PreviousArrears, decimal TotalDue, decimal AmountPaid, decimal ExtraAmount);

/// <summary>The apartment's spare fund: every overpayment, newest month first.</summary>
public sealed record SpareFundDto(int ApartmentId, string ApartmentName, decimal Balance, IReadOnlyList<SpareFundEntryDto> Entries);

public class PaymentRequest
{
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public PaymentMode Mode { get; set; } = PaymentMode.Upi;
    public string? Reference { get; set; }
    public string? Notes { get; set; }
}
