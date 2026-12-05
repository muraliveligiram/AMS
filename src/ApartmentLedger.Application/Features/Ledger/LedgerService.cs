using System.Globalization;
using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Payments;
using ApartmentLedger.Application.Features.Water;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Ledger;

public interface ILedgerService
{
    Task<ApartmentLedgerDto> GetApartmentLedgerAsync(int apartmentId, int? month, int? year, CancellationToken ct);

    /// <summary>
    /// The statement for one flat. Computed from the whole apartment ledger so that the flat's share
    /// (including any rounding remainder) is exactly what the admin ledger shows.
    /// No authorisation here – callers (admin endpoint / owner portal) must check access first.
    /// </summary>
    Task<FlatLedgerDto> GetFlatLedgerAsync(int flatId, int? month, int? year, CancellationToken ct);

    /// <summary>
    /// Running payment position of every flat, month by month, from the apartment's first month with any
    /// expense or payment through the later of <paramref name="includeThrough"/> and the latest such month.
    /// Each month's unpaid balance is carried into the next month as arrears; overpayments are not carried
    /// (they go to the spare fund).
    /// </summary>
    Task<IReadOnlyList<FlatMonthPosition>> GetAccountPositionsAsync(int apartmentId, MonthPeriod? includeThrough, CancellationToken ct);
}

public sealed class LedgerService(IApplicationDbContext db) : ILedgerService
{
    private static readonly CultureInfo IndianCulture = CreateIndianCulture();

    public async Task<ApartmentLedgerDto> GetApartmentLedgerAsync(int apartmentId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var data = await LoadAsync(apartmentId, period, ct);
        return BuildApartmentLedger(data, period);
    }

    public async Task<FlatLedgerDto> GetFlatLedgerAsync(int flatId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var apartmentId = await db.Flats.Where(f => f.Id == flatId).Select(f => (int?)f.ApartmentId).FirstOrDefaultAsync(ct)
                          ?? throw NotFoundException.For("Flat", flatId);

        var data = await LoadAsync(apartmentId, period, ct);
        var ledger = BuildApartmentLedger(data, period);
        var row = ledger.Flats.Single(r => r.FlatId == flatId);

        var flatItems = data.FlatExpenses
            .Where(e => e.FlatId == flatId)
            .Select(e => new FlatExpenseItemDto(e.Id, e.CategoryId, e.CategoryName, e.Amount, e.Description))
            .ToList();

        var formula = new ShareFormulaDto(
            ledger.SplitMethod, ledger.TotalCommonExpense, ledger.FlatCount, row.AreaSqFt, ledger.TotalAreaSqFt,
            row.CommonShare, row.RoundingAdjustment,
            BuildFormulaText(ledger.SplitMethod, ledger.TotalCommonExpense, ledger.FlatCount, row.AreaSqFt, ledger.TotalAreaSqFt, row),
            row.IsExcluded);

        var reading = await db.WaterMeterReadings.AsNoTracking()
            .FirstOrDefaultAsync(r => r.FlatId == flatId && r.Month == period.Month && r.Year == period.Year, ct);
        var water = new FlatWaterDto(
            reading?.OpeningReading, reading?.ClosingReading, row.WaterLiters,
            row.WaterCharge, WaterRoundingAdjustment(ledger.Water, row),
            ledger.Water.TankerCount, ledger.Water.TotalCost, ledger.Water.TotalLiters, ledger.Water.RatePerLiter,
            BuildWaterText(ledger.Water, row));

        var payments = await db.Payments.AsNoTracking()
            .Where(p => p.FlatId == flatId && p.Month == period.Month && p.Year == period.Year)
            .OrderBy(p => p.PaidOn).ThenBy(p => p.Id)
            .Select(p => new FlatPaymentItemDto(p.Id, p.Amount, p.PaidOn, p.Mode, p.Reference))
            .ToListAsync(ct);
        var positions = await GetAccountPositionsAsync(apartmentId, period, ct);
        var position = positions.FirstOrDefault(p => p.FlatId == flatId && p.Period == period)?.Position
                       ?? PaymentCalculator.Settle(row.TotalDue, payments.Sum(p => p.Amount));

        return new FlatLedgerDto(
            row.FlatId, row.FlatNumber, ledger.ApartmentId, ledger.ApartmentName, row.OwnerName,
            period.Month, period.Year,
            ledger.TotalCommonExpense, ledger.CategoryBreakdown, formula, row.CommonShare,
            flatItems, row.FlatSpecificTotal, water, row.TotalDue,
            new FlatPaymentSummaryDto(position.PreviousArrears, position.TotalPayable,
                position.AmountPaid, position.BalanceDue, position.ExtraAmount, position.Status, payments));
    }

    public async Task<IReadOnlyList<FlatMonthPosition>> GetAccountPositionsAsync(int apartmentId, MonthPeriod? includeThrough, CancellationToken ct)
    {
        var (apartment, flats) = await LoadApartmentAsync(apartmentId, ct);
        var flatIds = flats.Select(f => f.Id).ToList();

        // Whole history in three queries; months are then built in memory with the same split as the monthly ledger.
        var common = (await db.ApartmentExpenses.AsNoTracking()
                .Where(e => e.ApartmentId == apartmentId)
                .Select(e => new { e.Year, e.Month, Line = new ExpenseLine(e.Id, 0, e.CategoryId, e.Category!.Name, e.Amount, e.Description) })
                .ToListAsync(ct))
            .ToLookup(e => MonthKey(e.Year, e.Month), e => e.Line);
        var specific = (await db.FlatExpenses.AsNoTracking()
                .Where(e => flatIds.Contains(e.FlatId))
                .Select(e => new { e.Year, e.Month, Line = new ExpenseLine(e.Id, e.FlatId, e.CategoryId, e.Category!.Name, e.Amount, e.Description) })
                .ToListAsync(ct))
            .ToLookup(e => MonthKey(e.Year, e.Month), e => e.Line);
        var tankers = (await db.WaterTankerPurchases.AsNoTracking()
                .Where(t => t.ApartmentId == apartmentId)
                .Select(t => new { t.Year, t.Month, Line = new TankerLine(t.TankerCount, t.TankerCount * t.PricePerTanker) })
                .ToListAsync(ct))
            .ToLookup(t => MonthKey(t.Year, t.Month), t => t.Line);
        var usage = (await db.WaterMeterReadings.AsNoTracking()
                .Where(r => flatIds.Contains(r.FlatId) && r.ClosingReading != null)
                .Select(r => new { r.Year, r.Month, Usage = new WaterUsage(r.FlatId, r.ClosingReading!.Value - r.OpeningReading) })
                .ToListAsync(ct))
            .ToLookup(r => MonthKey(r.Year, r.Month), r => r.Usage);
        var paid = (await db.Payments.AsNoTracking()
                .Where(p => flatIds.Contains(p.FlatId))
                .GroupBy(p => new { p.FlatId, p.Year, p.Month })
                .Select(g => new { g.Key.FlatId, g.Key.Year, g.Key.Month, Amount = g.Sum(p => p.Amount) })
                .ToListAsync(ct))
            .ToDictionary(p => (p.FlatId, MonthKey(p.Year, p.Month)), p => p.Amount);

        var activeMonths = common.Select(g => g.Key).Concat(specific.Select(g => g.Key)).Concat(tankers.Select(g => g.Key))
            .Concat(paid.Keys.Select(k => k.Item2)).ToList();
        if (includeThrough is { } through) activeMonths.Add(MonthKey(through.Year, through.Month));
        if (activeMonths.Count == 0 || flats.Count == 0) return [];

        var first = activeMonths.Min();
        var last = activeMonths.Max();
        var months = Enumerable.Range(first, last - first + 1).ToList();

        // dues[flatId][i] = flat's total due for months[i]
        var dues = flats.ToDictionary(f => f.Id, _ => new decimal[months.Count]);
        for (var i = 0; i < months.Count; i++)
        {
            var key = months[i];
            var monthLedger = BuildApartmentLedger(
                new LedgerData(apartment, flats, common[key].ToList(), specific[key].ToList(), tankers[key].ToList(), usage[key].ToList()), FromKey(key));
            foreach (var row in monthLedger.Flats) dues[row.FlatId][i] = row.TotalDue;
        }

        var result = new List<FlatMonthPosition>(flats.Count * months.Count);
        foreach (var flat in flats)
        {
            var running = PaymentCalculator.SettleRunning(
                months.Select((key, i) => (dues[flat.Id][i], paid.GetValueOrDefault((flat.Id, key)))));
            for (var i = 0; i < months.Count; i++)
                result.Add(new FlatMonthPosition(flat.Id, flat.FlatNumber, FromKey(months[i]), running[i]));
        }
        return result;
    }

    private static int MonthKey(int year, int month) => year * 12 + month - 1;

    private static MonthPeriod FromKey(int key) => new(key / 12, key % 12 + 1);

    internal static ApartmentLedgerDto BuildApartmentLedger(LedgerData data, MonthPeriod period)
    {
        var totalCommon = data.CommonExpenses.Sum(e => e.Amount);

        var breakdown = data.CommonExpenses
            .GroupBy(e => new { e.CategoryId, e.CategoryName })
            .Select(g => new CategoryTotalDto(g.Key.CategoryId, g.Key.CategoryName, g.Sum(e => e.Amount), g.Count()))
            .OrderByDescending(c => c.Amount).ThenBy(c => c.CategoryName)
            .ToList();

        // Unassigned flats set to be excluded drop out of the split, so the others absorb their share.
        // If every flat would be excluded, nobody is: the month's common expenses must still be covered.
        var excluded = data.Flats.Where(f => f.IsExcludedFromCommonExpenses(period.Year, period.Month)).Select(f => f.Id).ToHashSet();
        if (excluded.Count == data.Flats.Count) excluded.Clear();
        var sharing = data.Flats.Where(f => !excluded.Contains(f.Id)).ToList();

        var shares = LedgerCalculator
            .CalculateShares(totalCommon, sharing.Select(f => new FlatShareInput(f.Id, f.AreaSqFt)).ToList(), data.Apartment.SplitMethod)
            .ToDictionary(s => s.FlatId);

        var flatTotals = data.FlatExpenses.GroupBy(e => e.FlatId).ToDictionary(g => g.Key, g => g.Sum(e => e.Amount));

        // Water: the month's tanker cost split across flats by metered liters.
        var liters = data.WaterUsage.ToDictionary(u => u.FlatId, u => u.Liters);
        var waterCost = data.Tankers.Sum(t => t.Amount);
        var waterBill = WaterCalculator.Calculate(waterCost,
            data.Flats.Select(f => new WaterUsage(f.Id, liters.GetValueOrDefault(f.Id))).ToList());
        var waterCharges = waterBill.Charges.ToDictionary(c => c.FlatId, c => c.Amount);
        var hasWaterData = waterCost > 0 || liters.Count > 0;
        var water = new WaterSummaryDto(
            data.Tankers.Sum(t => t.TankerCount), waterCost, waterBill.TotalLiters, waterBill.RatePerLiter,
            waterBill.Charges.Sum(c => c.Amount), waterBill.Unallocated,
            hasWaterData ? data.Flats.Count(f => !liters.ContainsKey(f.Id)) : 0);

        var rows = data.Flats.Select(f =>
        {
            var share = shares.GetValueOrDefault(f.Id) ?? new FlatShareResult(f.Id, 0m, 0m);
            var specific = flatTotals.GetValueOrDefault(f.Id);
            var owner = f.Owners
                .Where(o => o.CoversMonth(period.Year, period.Month))
                .OrderByDescending(o => o.OwnershipStartDate)
                .FirstOrDefault();
            var waterCharge = waterCharges[f.Id];
            return new LedgerFlatRowDto(f.Id, f.FlatNumber, f.Floor, f.AreaSqFt, owner?.OwnerName,
                share.Share, share.RoundingAdjustment, specific,
                liters.TryGetValue(f.Id, out var l) ? l : null, waterCharge,
                share.Share + specific + waterCharge, excluded.Contains(f.Id));
        }).ToList();

        var totalSpecific = rows.Sum(r => r.FlatSpecificTotal);
        return new ApartmentLedgerDto(
            data.Apartment.Id, data.Apartment.Name, data.Apartment.SplitMethod, period.Month, period.Year,
            sharing.Count, sharing.Sum(f => f.AreaSqFt),
            totalCommon, totalSpecific, water.TotalCharged, rows.Sum(r => r.TotalDue),
            water, breakdown, rows);
    }

    private async Task<LedgerData> LoadAsync(int apartmentId, MonthPeriod period, CancellationToken ct)
    {
        var (apartment, flats) = await LoadApartmentAsync(apartmentId, ct);

        var common = await db.ApartmentExpenses.AsNoTracking()
            .Where(e => e.ApartmentId == apartmentId && e.Month == period.Month && e.Year == period.Year)
            .Select(e => new ExpenseLine(e.Id, 0, e.CategoryId, e.Category!.Name, e.Amount, e.Description))
            .ToListAsync(ct);

        var flatIds = flats.Select(f => f.Id).ToList();
        var specific = await db.FlatExpenses.AsNoTracking()
            .Where(e => flatIds.Contains(e.FlatId) && e.Month == period.Month && e.Year == period.Year)
            .OrderBy(e => e.Id)
            .Select(e => new ExpenseLine(e.Id, e.FlatId, e.CategoryId, e.Category!.Name, e.Amount, e.Description))
            .ToListAsync(ct);

        var tankers = await db.WaterTankerPurchases.AsNoTracking()
            .Where(t => t.ApartmentId == apartmentId && t.Month == period.Month && t.Year == period.Year)
            .Select(t => new TankerLine(t.TankerCount, t.TankerCount * t.PricePerTanker))
            .ToListAsync(ct);
        var usage = await db.WaterMeterReadings.AsNoTracking()
            .Where(r => flatIds.Contains(r.FlatId) && r.Month == period.Month && r.Year == period.Year && r.ClosingReading != null)
            .Select(r => new WaterUsage(r.FlatId, r.ClosingReading!.Value - r.OpeningReading))
            .ToListAsync(ct);

        return new LedgerData(apartment, flats, common, specific, tankers, usage);
    }

    private async Task<(Apartment Apartment, List<Flat> Flats)> LoadApartmentAsync(int apartmentId, CancellationToken ct)
    {
        var apartment = await db.Apartments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == apartmentId, ct)
                        ?? throw NotFoundException.For("Apartment", apartmentId);

        // Deterministic order: the last flat in this order absorbs the rounding remainder.
        var flats = await db.Flats.AsNoTracking()
            .Where(f => f.ApartmentId == apartmentId)
            .Include(f => f.Owners)
            .ToListAsync(ct);
        flats = flats.InLedgerOrder().ToList();
        return (apartment, flats);
    }

    private static string BuildFormulaText(SplitMethod method, decimal total, int flatCount, decimal flatArea, decimal totalArea, LedgerFlatRowDto row)
    {
        if (row.IsExcluded)
            return $"Excluded from common expenses this month (no owner) – {Inr(total)} is shared by the other {flatCount} flat{(flatCount == 1 ? "" : "s")}";
        var text = method switch
        {
            SplitMethod.ByArea =>
                $"{Inr(total)} × ({flatArea.ToString("#,##0.##", IndianCulture)} sq ft ÷ {totalArea.ToString("#,##0.##", IndianCulture)} sq ft) = {Inr(row.CommonShare - row.RoundingAdjustment)}",
            _ => $"{Inr(total)} ÷ {flatCount} flat{(flatCount == 1 ? "" : "s")} = {Inr(row.CommonShare - row.RoundingAdjustment)}"
        };
        if (row.RoundingAdjustment != 0)
            text += $" {(row.RoundingAdjustment > 0 ? "+" : "−")} {Inr(Math.Abs(row.RoundingAdjustment))} rounding adjustment = {Inr(row.CommonShare)}";
        return text;
    }

    private static string? BuildWaterText(WaterSummaryDto water, LedgerFlatRowDto row)
    {
        if (water.TotalCost == 0 || water.RatePerLiter is null || row.WaterLiters is not { } liters) return null;
        var adjustment = WaterRoundingAdjustment(water, row);
        var text = $"{Inr(water.TotalCost)} × ({Liters(liters)} ÷ {Liters(water.TotalLiters)}) = {Inr(row.WaterCharge - adjustment)}";
        if (adjustment != 0)
            text += $" {(adjustment > 0 ? "+" : "−")} {Inr(Math.Abs(adjustment))} rounding adjustment = {Inr(row.WaterCharge)}";
        return text;
    }

    /// <summary>The remainder the last consuming flat absorbs so water charges sum to the tanker cost (0 for others).</summary>
    private static decimal WaterRoundingAdjustment(WaterSummaryDto water, LedgerFlatRowDto row) =>
        water.TotalLiters > 0 && row.WaterLiters is { } liters
            ? row.WaterCharge - LedgerCalculator.Round(water.TotalCost * liters / water.TotalLiters)
            : 0;

    private static string Liters(decimal liters) => liters.ToString("#,##0.##", IndianCulture) + " L";

    private static string Inr(decimal amount) => "₹" + amount.ToString("#,##0.00", IndianCulture);

    private static CultureInfo CreateIndianCulture()
    {
        // Indian digit grouping (1,23,456.00) independent of the server's ICU data.
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberGroupSizes = [3, 2];
        return culture;
    }

    internal sealed record ExpenseLine(int Id, int FlatId, int CategoryId, string CategoryName, decimal Amount, string? Description);

    internal sealed record TankerLine(int TankerCount, decimal Amount);

    internal sealed record LedgerData(
        Apartment Apartment, IReadOnlyList<Flat> Flats, IReadOnlyList<ExpenseLine> CommonExpenses, IReadOnlyList<ExpenseLine> FlatExpenses,
        IReadOnlyList<TankerLine> Tankers, IReadOnlyList<WaterUsage> WaterUsage);
}
