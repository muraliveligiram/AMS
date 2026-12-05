using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

/// <summary>A common expense line item for an apartment in a given month; shared across all flats.</summary>
public class ApartmentExpense : BaseEntity
{
    public int ApartmentId { get; set; }
    public int CategoryId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public string? Description { get; set; }
    public string? BillReference { get; set; }

    public Apartment? Apartment { get; set; }
    public ExpenseCategory? Category { get; set; }
}
