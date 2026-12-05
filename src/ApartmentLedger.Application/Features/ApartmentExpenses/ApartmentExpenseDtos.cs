namespace ApartmentLedger.Application.Features.ApartmentExpenses;

public sealed record ApartmentExpenseDto(
    int Id, int ApartmentId, int CategoryId, string CategoryName, int Month, int Year, decimal Amount,
    DateOnly ExpenseDate, string? Description, string? BillReference, string? CreatedBy, DateTime CreatedAt);

public sealed record MonthlyApartmentExpensesDto(
    int ApartmentId, string ApartmentName, int Month, int Year, IReadOnlyList<ApartmentExpenseDto> Items, decimal Total);

public class ApartmentExpenseRequest
{
    public int CategoryId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Defaults to the first day of Month/Year when omitted.</summary>
    public DateOnly? ExpenseDate { get; set; }

    public string? Description { get; set; }
    public string? BillReference { get; set; }
}

/// <summary>One row of the monthly expense grid. Id = null → new line item.</summary>
public class ApartmentExpenseLineRequest
{
    public int? Id { get; set; }
    public int CategoryId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly? ExpenseDate { get; set; }
    public string? Description { get; set; }
    public string? BillReference { get; set; }
}

/// <summary>
/// Saves the whole monthly grid in one transaction: rows with an Id are updated, rows without are
/// created, and <see cref="DeletedIds"/> are (soft) deleted.
/// </summary>
public class SaveMonthlyExpensesRequest
{
    public int Month { get; set; }
    public int Year { get; set; }
    public List<ApartmentExpenseLineRequest> Items { get; set; } = [];
    public List<int> DeletedIds { get; set; } = [];
}
