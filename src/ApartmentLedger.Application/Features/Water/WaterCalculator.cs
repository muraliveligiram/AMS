using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Ledger;

namespace ApartmentLedger.Application.Features.Water;

/// <summary>Liters one flat's meter recorded in a month.</summary>
public sealed record WaterUsage(int FlatId, decimal Liters);

/// <param name="RoundingAdjustment">Non-zero only for the last consuming flat: the remainder that makes the charges add up to the tanker cost.</param>
public sealed record WaterCharge(int FlatId, decimal Liters, decimal Amount, decimal RoundingAdjustment);

/// <param name="RatePerLiter">Total cost ÷ total liters (unrounded); null when no liters were recorded.</param>
public sealed record WaterBill(decimal TotalCost, decimal TotalLiters, decimal? RatePerLiter, IReadOnlyList<WaterCharge> Charges)
{
    /// <summary>Tanker cost that could not be charged to any flat because no consumption was recorded.</summary>
    public decimal Unallocated => TotalCost - Charges.Sum(c => c.Amount);
}

/// <summary>
/// Pure split of a month's water-tanker cost across flats by metered consumption:
/// rate per liter = total tanker cost ÷ total liters consumed; flat charge = liters × rate.
/// Each charge is rounded to 2 decimals (midpoint away from zero) and the remainder goes to the last flat
/// (in the supplied order) that used any water, so Σ charges == total cost exactly.
/// </summary>
public static class WaterCalculator
{
    public static WaterBill Calculate(decimal totalCost, IReadOnlyList<WaterUsage> usages)
    {
        ArgumentNullException.ThrowIfNull(usages);
        if (totalCost < 0) throw new BusinessRuleException("Water cost cannot be negative.");
        if (usages.Any(u => u.Liters < 0)) throw new BusinessRuleException("Water consumption cannot be negative.");

        var totalLiters = usages.Sum(u => u.Liters);
        if (totalLiters == 0)
            return new WaterBill(totalCost, 0, null, usages.Select(u => new WaterCharge(u.FlatId, u.Liters, 0, 0)).ToList());

        var lastConsumer = usages.Select((u, i) => (u, i)).Last(x => x.u.Liters > 0).i;
        var charges = new List<WaterCharge>(usages.Count);
        decimal allocated = 0;
        for (var i = 0; i < usages.Count; i++)
        {
            var u = usages[i];
            var rounded = LedgerCalculator.Round(totalCost * u.Liters / totalLiters);
            if (i != lastConsumer)
            {
                charges.Add(new WaterCharge(u.FlatId, u.Liters, rounded, 0));
                allocated += rounded;
            }
            else
            {
                charges.Add(new WaterCharge(u.FlatId, u.Liters, 0, 0)); // placeholder, set below
            }
        }
        var last = totalCost - allocated;
        var exact = LedgerCalculator.Round(totalCost * usages[lastConsumer].Liters / totalLiters);
        charges[lastConsumer] = new WaterCharge(usages[lastConsumer].FlatId, usages[lastConsumer].Liters, last, last - exact);

        return new WaterBill(totalCost, totalLiters, totalCost / totalLiters, charges);
    }
}
