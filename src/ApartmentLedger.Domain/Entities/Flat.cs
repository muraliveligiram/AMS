using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

public class Flat : BaseEntity
{
    public int ApartmentId { get; set; }
    public string FlatNumber { get; set; } = string.Empty;
    public int Floor { get; set; }
    public decimal AreaSqFt { get; set; }
    public bool IsOccupied { get; set; }

    /// <summary>
    /// When set (always the 1st of a month), the flat pays no share of common expenses in any month from
    /// this one onward in which it has no owner; that month's common expenses are split across the other flats.
    /// Null = the flat always shares common expenses.
    /// </summary>
    public DateOnly? ExcludeWhenUnassignedFrom { get; set; }

    /// <summary>True when the flat is left out of the given month's common-expense split.</summary>
    public bool IsExcludedFromCommonExpenses(int year, int month) =>
        ExcludeWhenUnassignedFrom is { } from
        && new DateOnly(year, month, 1) >= from
        && !Owners.Any(o => !o.IsDeleted && o.CoversMonth(year, month));

    public Apartment? Apartment { get; set; }
    public ICollection<FlatOwner> Owners { get; set; } = new List<FlatOwner>();
    public ICollection<FlatExpense> Expenses { get; set; } = new List<FlatExpense>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<WaterMeterReading> WaterReadings { get; set; } = new List<WaterMeterReading>();
}
