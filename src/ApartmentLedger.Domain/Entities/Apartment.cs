using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Domain.Entities;

public class Apartment : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// Planned number of flats in the building (informational). Shares are always split across the
    /// flats actually registered, so they add up to the expense total.
    /// </summary>
    public int TotalFlats { get; set; }

    public SplitMethod SplitMethod { get; set; } = SplitMethod.Equal;

    public ICollection<Flat> Flats { get; set; } = new List<Flat>();
    public ICollection<ApartmentExpense> Expenses { get; set; } = new List<ApartmentExpense>();
    public ICollection<ApartmentAdminAssignment> Admins { get; set; } = new List<ApartmentAdminAssignment>();
}
