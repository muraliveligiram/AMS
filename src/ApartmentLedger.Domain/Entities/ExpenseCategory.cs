using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

public class ExpenseCategory : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public static readonly IReadOnlyList<string> Defaults =
    [
        "Electricity", "Water", "Security", "Housekeeping", "Lift Maintenance", "Repairs", "Sinking Fund", "Misc"
    ];
}
