using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Application.Features.Ledger;

public sealed record FlatShareInput(int FlatId, decimal AreaSqFt);

/// <param name="Share">The amount the flat pays towards common expenses (2 decimals).</param>
/// <param name="RoundingAdjustment">
/// Non-zero only for the last flat: the remainder added so that all shares sum exactly to the total.
/// </param>
public sealed record FlatShareResult(int FlatId, decimal Share, decimal RoundingAdjustment);

/// <summary>
/// Pure, side-effect-free split of a common expense total across flats.
/// <list type="bullet">
/// <item><c>Equal</c>: share = total / flatCount</item>
/// <item><c>ByArea</c>: share = total × (flatArea / sumOfAreas)</item>
/// </list>
/// Each share is rounded to 2 decimals (midpoint away from zero); the rounding remainder goes to the
/// last flat in the supplied order so that Σ shares == total exactly.
/// </summary>
public static class LedgerCalculator
{
    public static IReadOnlyList<FlatShareResult> CalculateShares(
        decimal totalCommonExpense, IReadOnlyList<FlatShareInput> flats, SplitMethod splitMethod)
    {
        ArgumentNullException.ThrowIfNull(flats);
        if (totalCommonExpense < 0)
            throw new BusinessRuleException("Total common expense cannot be negative.");
        if (flats.Count == 0)
            return [];

        var rawShares = splitMethod switch
        {
            SplitMethod.Equal => flats.Select(_ => totalCommonExpense / flats.Count).ToList(),
            SplitMethod.ByArea => SplitByArea(totalCommonExpense, flats),
            _ => throw new BusinessRuleException($"Unsupported split method '{splitMethod}'.")
        };

        var results = new List<FlatShareResult>(flats.Count);
        decimal allocated = 0;
        for (var i = 0; i < flats.Count; i++)
        {
            var rounded = Round(rawShares[i]);
            if (i < flats.Count - 1)
            {
                results.Add(new FlatShareResult(flats[i].FlatId, rounded, 0m));
                allocated += rounded;
            }
            else
            {
                var last = totalCommonExpense - allocated;
                results.Add(new FlatShareResult(flats[i].FlatId, last, last - rounded));
            }
        }

        return results;
    }

    public static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static List<decimal> SplitByArea(decimal total, IReadOnlyList<FlatShareInput> flats)
    {
        if (flats.Any(f => f.AreaSqFt <= 0))
            throw new BusinessRuleException("Every flat needs an area greater than zero to split expenses by area.");
        var totalArea = flats.Sum(f => f.AreaSqFt);
        return flats.Select(f => total * f.AreaSqFt / totalArea).ToList();
    }
}
