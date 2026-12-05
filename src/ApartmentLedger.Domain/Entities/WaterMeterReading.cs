using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

/// <summary>
/// One flat's water meter for one month, in liters. The opening reading is normally the previous month's
/// closing reading (carried forward); the closing reading is entered at month end. Consumption is the
/// difference. A row with no closing reading yet only records the starting point.
/// </summary>
public class WaterMeterReading : BaseEntity
{
    public int FlatId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal OpeningReading { get; set; }
    public decimal? ClosingReading { get; set; }

    public Flat? Flat { get; set; }

    /// <summary>Liters used in the month; null until the closing reading is entered.</summary>
    public decimal? Consumption => ClosingReading - OpeningReading;
}
