using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

/// <summary>
/// Water tankers bought for an apartment in a month. The month's tanker cost is divided across flats in
/// proportion to the liters each flat's meter recorded (see WaterCalculator).
/// </summary>
public class WaterTankerPurchase : BaseEntity
{
    public int ApartmentId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public int TankerCount { get; set; }
    public decimal PricePerTanker { get; set; }
    public DateOnly? DeliveredOn { get; set; }
    public string? Description { get; set; }

    public Apartment? Apartment { get; set; }

    public decimal Amount => TankerCount * PricePerTanker;
}
