namespace ApartmentLedger.Application.Features.FlatExpenses;

public sealed record FlatExpenseDto(
    int Id, int FlatId, string FlatNumber, int CategoryId, string CategoryName, int Month, int Year,
    decimal Amount, string? Description, string? CreatedBy, DateTime CreatedAt);

public sealed record MonthlyFlatExpensesDto(
    int FlatId, string FlatNumber, int ApartmentId, int Month, int Year, IReadOnlyList<FlatExpenseDto> Items, decimal Total);

/// <summary>All flat-specific charges of an apartment for one month (admin overview).</summary>
public sealed record ApartmentFlatExpensesDto(int ApartmentId, int Month, int Year, IReadOnlyList<FlatExpenseDto> Items, decimal Total);

public class FlatExpenseRequest
{
    public int CategoryId { get; set; }
    public int Month { get; set; }
    public int Year { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}
