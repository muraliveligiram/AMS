using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

/// <summary>
/// One ownership period of a flat. The current owner has <see cref="OwnershipEndDate"/> = null;
/// earlier rows are kept as history when ownership changes.
/// </summary>
public class FlatOwner : BaseEntity
{
    public int FlatId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateOnly OwnershipStartDate { get; set; }
    public DateOnly? OwnershipEndDate { get; set; }

    public Flat? Flat { get; set; }
    public ApplicationUser? User { get; set; }

    public bool IsCurrent => OwnershipEndDate is null;

    /// <summary>True when this ownership period overlaps the given calendar month.</summary>
    public bool CoversMonth(int year, int month)
    {
        var monthStart = new DateOnly(year, month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        return OwnershipStartDate <= monthEnd && (OwnershipEndDate is null || OwnershipEndDate >= monthStart);
    }
}
