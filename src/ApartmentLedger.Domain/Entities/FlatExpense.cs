using ApartmentLedger.Domain.Common;

namespace ApartmentLedger.Domain.Entities;

/// <summary>A charge that applies to one flat only (penalty, parking, personal repair, ...).</summary>
public class FlatExpense : BaseEntity
{
    public int FlatId { get; set; }
    public int CategoryId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }

    public Flat? Flat { get; set; }
    public ExpenseCategory? Category { get; set; }
}
