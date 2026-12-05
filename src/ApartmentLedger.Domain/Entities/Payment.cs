using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Domain.Entities;

/// <summary>
/// Money received from a flat towards its dues for a given month. A month can have several
/// payments (instalments). Anything paid above the month's total due is "extra" and is credited to
/// the apartment's spare fund (computed, see PaymentCalculator).
/// </summary>
public class Payment : BaseEntity
{
    public int FlatId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public PaymentMode Mode { get; set; } = PaymentMode.Upi;
    public string? Reference { get; set; }
    public string? Notes { get; set; }

    public Flat? Flat { get; set; }
}
