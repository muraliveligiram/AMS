using ApartmentLedger.Application.Common.Models;

namespace ApartmentLedger.Application.Features.Flats;

public sealed record FlatDto(
    int Id, int ApartmentId, string FlatNumber, int Floor, decimal AreaSqFt, bool IsOccupied,
    DateOnly? ExcludeWhenUnassignedFrom,
    int? CurrentOwnerId, string? CurrentOwnerName, string? CurrentOwnerUserId);

public class FlatQuery : PagedRequest;

public class FlatRequest
{
    public string FlatNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public decimal AreaSqFt { get; set; }
    public bool IsOccupied { get; set; }

    /// <summary>
    /// First month from which the flat is excluded from common expenses while it has no owner
    /// (any day in the month; stored as the 1st). Null = never excluded.
    /// </summary>
    public DateOnly? ExcludeWhenUnassignedFrom { get; set; }
}

/// <summary>
/// Creates a numeric range of flats, e.g. From=101, To=110 → 101…110.
/// Floor is derived as number / 100 (101 → 1, 1203 → 12) unless <see cref="Floor"/> is given.
/// </summary>
public class BulkFlatRequest
{
    public const int MaxFlats = 500;

    public int From { get; set; }
    public int To { get; set; }
    public string? Prefix { get; set; }
    public int? Floor { get; set; }
    public decimal AreaSqFt { get; set; }
    public bool IsOccupied { get; set; }

    /// <summary>
    /// First month from which the flat is excluded from common expenses while it has no owner
    /// (any day in the month; stored as the 1st). Null = never excluded.
    /// </summary>
    public DateOnly? ExcludeWhenUnassignedFrom { get; set; }
}

public sealed record BulkFlatResult(int Created, IReadOnlyList<FlatDto> Flats);
