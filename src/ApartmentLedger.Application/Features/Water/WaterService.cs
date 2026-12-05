using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Water;

public interface IWaterService
{
    /// <summary>Tankers and every flat's meter readings for the month, with the resulting per-flat water charge.</summary>
    Task<MonthlyWaterDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct);

    /// <summary>Saves the month's tankers and readings in one transaction.</summary>
    Task<MonthlyWaterDto> SaveMonthAsync(int apartmentId, SaveMonthlyWaterRequest request, CancellationToken ct);
}

public sealed class WaterService(IApplicationDbContext db, IValidator<SaveMonthlyWaterRequest> validator) : IWaterService
{
    public async Task<MonthlyWaterDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var apartment = await db.Apartments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == apartmentId, ct)
                        ?? throw NotFoundException.For("Apartment", apartmentId);

        var flats = (await db.Flats.AsNoTracking().Where(f => f.ApartmentId == apartmentId).Include(f => f.Owners).ToListAsync(ct))
            .InLedgerOrder().ToList();
        var flatIds = flats.Select(f => f.Id).ToList();

        var tankers = await db.WaterTankerPurchases.AsNoTracking()
            .Where(t => t.ApartmentId == apartmentId && t.Month == period.Month && t.Year == period.Year)
            .OrderBy(t => t.DeliveredOn).ThenBy(t => t.Id)
            .Select(t => new WaterTankerDto(t.Id, t.TankerCount, t.PricePerTanker, t.TankerCount * t.PricePerTanker, t.DeliveredOn, t.Description))
            .ToListAsync(ct);

        var readings = await db.WaterMeterReadings.AsNoTracking()
            .Where(r => flatIds.Contains(r.FlatId) && r.Month == period.Month && r.Year == period.Year)
            .ToDictionaryAsync(r => r.FlatId, ct);
        var previous = await LatestClosingBeforeAsync(flatIds, period, ct);

        var totalCost = tankers.Sum(t => t.Amount);
        var bill = WaterCalculator.Calculate(totalCost, flats
            .Select(f => new WaterUsage(f.Id, readings.GetValueOrDefault(f.Id)?.Consumption ?? 0)).ToList());
        var charges = bill.Charges.ToDictionary(c => c.FlatId, c => c.Amount);

        var rows = flats.Select(f =>
        {
            var r = readings.GetValueOrDefault(f.Id);
            decimal? prev = previous.TryGetValue(f.Id, out var p) ? p : null;
            var owner = f.Owners.Where(o => o.CoversMonth(period.Year, period.Month))
                .OrderByDescending(o => o.OwnershipStartDate).FirstOrDefault();
            return new WaterReadingRowDto(
                f.Id, f.FlatNumber, f.Floor, owner?.OwnerName,
                r?.Id, r?.OpeningReading ?? prev, r?.ClosingReading, r?.Consumption,
                r is null && prev is not null, prev, charges.GetValueOrDefault(f.Id));
        }).ToList();

        var hasWaterData = totalCost > 0 || readings.Count > 0;
        return new MonthlyWaterDto(
            apartmentId, apartment.Name, period.Month, period.Year,
            tankers, tankers.Sum(t => t.TankerCount), totalCost,
            bill.TotalLiters, bill.RatePerLiter, bill.Charges.Sum(c => c.Amount), bill.Unallocated,
            hasWaterData ? rows.Count(r => r.ClosingReading is null) : 0,
            rows);
    }

    public async Task<MonthlyWaterDto> SaveMonthAsync(int apartmentId, SaveMonthlyWaterRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        if (!await db.Apartments.AnyAsync(a => a.Id == apartmentId, ct))
            throw NotFoundException.For("Apartment", apartmentId);

        // Tankers: create / update / delete, as on the monthly expense grid.
        var existingTankers = await db.WaterTankerPurchases
            .Where(t => t.ApartmentId == apartmentId && t.Month == request.Month && t.Year == request.Year)
            .ToDictionaryAsync(t => t.Id, ct);
        var unknown = request.Tankers.Where(t => t.Id.HasValue).Select(t => t.Id!.Value)
            .Concat(request.DeletedTankerIds).Where(id => !existingTankers.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
            throw new NotFoundException($"Tanker line(s) not found for this apartment/month: {string.Join(", ", unknown)}.");

        foreach (var id in request.DeletedTankerIds) db.WaterTankerPurchases.Remove(existingTankers[id]);
        foreach (var line in request.Tankers)
        {
            var t = line.Id is { } id ? existingTankers[id] : new WaterTankerPurchase { ApartmentId = apartmentId };
            t.Month = request.Month;
            t.Year = request.Year;
            t.TankerCount = line.TankerCount;
            t.PricePerTanker = decimal.Round(line.PricePerTanker, 2);
            t.DeliveredOn = line.DeliveredOn;
            t.Description = string.IsNullOrWhiteSpace(line.Description) ? null : line.Description.Trim();
            if (line.Id is null) db.WaterTankerPurchases.Add(t);
        }

        // Readings: every flat must belong to this apartment.
        var flatIds = request.Readings.Select(r => r.FlatId).ToList();
        var validFlatIds = await db.Flats.Where(f => f.ApartmentId == apartmentId && flatIds.Contains(f.Id)).Select(f => f.Id).ToListAsync(ct);
        var foreign = flatIds.Except(validFlatIds).ToList();
        if (foreign.Count > 0)
            throw new BusinessRuleException($"Flat id(s) {string.Join(", ", foreign)} do not belong to this apartment.");

        var existing = await db.WaterMeterReadings
            .Where(r => flatIds.Contains(r.FlatId) && r.Month == request.Month && r.Year == request.Year)
            .ToDictionaryAsync(r => r.FlatId, ct);
        var next = MonthPeriod.From(request.Year, request.Month).FirstDay.AddMonths(1);
        var nextMonth = await db.WaterMeterReadings
            .Where(r => flatIds.Contains(r.FlatId) && r.Month == next.Month && r.Year == next.Year)
            .ToDictionaryAsync(r => r.FlatId, ct);

        foreach (var line in request.Readings)
        {
            var row = existing.GetValueOrDefault(line.FlatId);
            if (line.OpeningReading is null)
            {
                if (row is not null) db.WaterMeterReadings.Remove(row);
                continue;
            }

            var oldClosing = row?.ClosingReading;
            if (row is null)
            {
                row = new WaterMeterReading { FlatId = line.FlatId, Month = request.Month, Year = request.Year };
                db.WaterMeterReadings.Add(row);
            }
            row.OpeningReading = decimal.Round(line.OpeningReading.Value, 2);
            row.ClosingReading = line.ClosingReading is { } c ? decimal.Round(c, 2) : null;

            // Keep the chain intact: a corrected closing reading moves next month's opening reading with it,
            // unless that opening was set to something else on purpose (e.g. a replaced meter).
            if (oldClosing is { } old && row.ClosingReading is { } now && old != now
                && nextMonth.GetValueOrDefault(line.FlatId) is { } following && following.OpeningReading == old)
            {
                if (following.ClosingReading is { } fc && fc < now)
                    throw new BusinessRuleException(
                        $"Flat {line.FlatId}: the new closing reading {now} is above next month's closing reading {fc}. Correct next month first.");
                following.OpeningReading = now;
            }
        }

        await db.SaveChangesAsync(ct);
        return await GetMonthAsync(apartmentId, request.Month, request.Year, ct);
    }

    /// <summary>Each flat's closing reading from its latest month before <paramref name="period"/> that has one.</summary>
    private async Task<Dictionary<int, decimal>> LatestClosingBeforeAsync(List<int> flatIds, MonthPeriod period, CancellationToken ct)
    {
        var key = period.Year * 12 + period.Month - 1;
        var earlier = await db.WaterMeterReadings.AsNoTracking()
            .Where(r => flatIds.Contains(r.FlatId) && r.ClosingReading != null && r.Year * 12 + r.Month - 1 < key)
            .Select(r => new { r.FlatId, r.Year, r.Month, Closing = r.ClosingReading!.Value })
            .ToListAsync(ct);
        return earlier.GroupBy(r => r.FlatId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Year).ThenByDescending(r => r.Month).First().Closing);
    }
}
