using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Application.Features.Ledger;

public sealed record CategoryTotalDto(int CategoryId, string CategoryName, decimal Amount, int ItemCount);

/// <param name="IsExcluded">
/// True when the flat has no owner this month and is set to be excluded while unassigned: it pays no common
/// share (flat-specific charges still apply) and the common expenses are split across the other flats.
/// </param>
/// <param name="WaterLiters">Liters the flat's meter recorded this month; null when there is no closing reading.</param>
/// <param name="WaterCharge">The flat's part of the month's water-tanker cost, by consumption.</param>
/// <param name="TotalDue">Common share + flat-specific charges + water charge.</param>
public sealed record LedgerFlatRowDto(
    int FlatId, string FlatNumber, int Floor, decimal AreaSqFt, string? OwnerName,
    decimal CommonShare, decimal RoundingAdjustment, decimal FlatSpecificTotal,
    decimal? WaterLiters, decimal WaterCharge, decimal TotalDue,
    bool IsExcluded);

/// <summary>
/// The month's metered water bill: tanker cost ÷ total liters = rate per liter.
/// <see cref="Unallocated"/> is tanker cost no flat was charged for (no consumption recorded);
/// <see cref="FlatsMissingReading"/> counts flats without a closing reading when the month has water data.
/// </summary>
public sealed record WaterSummaryDto(
    int TankerCount, decimal TotalCost, decimal TotalLiters, decimal? RatePerLiter,
    decimal TotalCharged, decimal Unallocated, int FlatsMissingReading);

/// <summary>
/// Admin ledger: every flat of an apartment for one month. <see cref="FlatCount"/> and
/// <see cref="TotalAreaSqFt"/> cover only the flats sharing common expenses (excluded flats are left out);
/// <see cref="Flats"/> lists every flat.
/// </summary>
public sealed record ApartmentLedgerDto(
    int ApartmentId, string ApartmentName, SplitMethod SplitMethod, int Month, int Year,
    int FlatCount, decimal TotalAreaSqFt,
    decimal TotalCommonExpense, decimal TotalFlatSpecific, decimal TotalWater, decimal GrandTotal,
    WaterSummaryDto Water,
    IReadOnlyList<CategoryTotalDto> CategoryBreakdown,
    IReadOnlyList<LedgerFlatRowDto> Flats);

public sealed record FlatExpenseItemDto(int Id, int CategoryId, string CategoryName, decimal Amount, string? Description);

/// <summary>
/// Inputs of the share formula, so the client can render it (e.g. "₹45,000.00 ÷ 20 flats = ₹2,250.00").
/// <see cref="Text"/> is a ready-made, INR-formatted rendering of the same formula.
/// </summary>
public sealed record ShareFormulaDto(
    SplitMethod SplitMethod, decimal TotalCommonExpense, int FlatCount, decimal FlatAreaSqFt, decimal TotalAreaSqFt,
    decimal Share, decimal RoundingAdjustment, string Text, bool IsExcluded);

/// <summary>
/// One flat's water for the month. <see cref="Text"/> is the INR-formatted formula,
/// e.g. "₹12,000.00 × (1,250 L ÷ 30,000 L) = ₹500.00".
/// </summary>
public sealed record FlatWaterDto(
    decimal? OpeningReading, decimal? ClosingReading, decimal? Liters,
    decimal Charge, decimal RoundingAdjustment,
    int TankerCount, decimal TotalCost, decimal TotalLiters, decimal? RatePerLiter, string? Text);

/// <summary>One flat's statement for one month (owner dashboard).</summary>
public sealed record FlatLedgerDto(
    int FlatId, string FlatNumber, int ApartmentId, string ApartmentName, string? OwnerName,
    int Month, int Year,
    decimal TotalCommonExpense,
    IReadOnlyList<CategoryTotalDto> CategoryBreakdown,
    ShareFormulaDto ShareFormula,
    decimal CommonShare,
    IReadOnlyList<FlatExpenseItemDto> FlatExpenses,
    decimal FlatSpecificTotal,
    FlatWaterDto Water,
    decimal TotalPayable,
    FlatPaymentSummaryDto Payment);

public sealed record FlatPaymentItemDto(int Id, decimal Amount, DateOnly PaidOn, PaymentMode Mode, string? Reference);

/// <summary>
/// How much of the month's total payable (arrears carried in + this month's charges) has been paid;
/// any unpaid balance carries to the next month, any extra is credited to the apartment spare fund.
/// </summary>
public sealed record FlatPaymentSummaryDto(
    decimal PreviousArrears, decimal TotalPayable,
    decimal AmountPaid, decimal BalanceDue, decimal ExtraAmount, PaymentStatus Status, IReadOnlyList<FlatPaymentItemDto> Payments);


/// <summary>One flat's running payment position for one month.</summary>
public sealed record FlatMonthPosition(int FlatId, string FlatNumber, MonthPeriod Period, PaymentPosition Position);
