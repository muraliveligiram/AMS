namespace ApartmentLedger.Application.Features.Water;

public sealed record WaterTankerDto(int Id, int TankerCount, decimal PricePerTanker, decimal Amount, DateOnly? DeliveredOn, string? Description);

/// <param name="ReadingId">Null when nothing is saved for this flat and month yet.</param>
/// <param name="OpeningReading">The saved opening reading, or (when nothing is saved) the previous month's closing reading.</param>
/// <param name="OpeningCarriedForward">True when <see cref="OpeningReading"/> is the previous month's closing reading, not yet saved for this month.</param>
/// <param name="PreviousClosingReading">The closing reading of the flat's latest earlier month, if any (for spotting meter changes).</param>
public sealed record WaterReadingRowDto(
    int FlatId, string FlatNumber, int Floor, string? OwnerName,
    int? ReadingId, decimal? OpeningReading, decimal? ClosingReading, decimal? Consumption,
    bool OpeningCarriedForward, decimal? PreviousClosingReading, decimal Charge);

/// <param name="RatePerLiter">Total tanker cost ÷ total liters; null when no consumption is recorded.</param>
/// <param name="Unallocated">Tanker cost not charged to any flat because no consumption is recorded yet.</param>
public sealed record MonthlyWaterDto(
    int ApartmentId, string ApartmentName, int Month, int Year,
    IReadOnlyList<WaterTankerDto> Tankers, int TankerCount, decimal TotalCost,
    decimal TotalLiters, decimal? RatePerLiter, decimal TotalCharged, decimal Unallocated,
    int FlatsMissingReading,
    IReadOnlyList<WaterReadingRowDto> Readings);

/// <summary>One tanker line. Id = null → new line.</summary>
public class WaterTankerLineRequest
{
    public int? Id { get; set; }
    public int TankerCount { get; set; }
    public decimal PricePerTanker { get; set; }
    public DateOnly? DeliveredOn { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// One flat's readings. Both null → the flat's reading for the month is removed.
/// An opening reading alone records the starting point (e.g. the first month).
/// </summary>
public class WaterReadingLineRequest
{
    public int FlatId { get; set; }
    public decimal? OpeningReading { get; set; }
    public decimal? ClosingReading { get; set; }
}

/// <summary>Saves a month's tankers and meter readings in one transaction.</summary>
public class SaveMonthlyWaterRequest
{
    public int Month { get; set; }
    public int Year { get; set; }
    public List<WaterTankerLineRequest> Tankers { get; set; } = [];
    public List<int> DeletedTankerIds { get; set; } = [];
    public List<WaterReadingLineRequest> Readings { get; set; } = [];
}
