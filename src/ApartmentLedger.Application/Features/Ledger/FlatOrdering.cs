using ApartmentLedger.Domain.Entities;

namespace ApartmentLedger.Application.Features.Ledger;

internal static class FlatOrdering
{
    /// <summary>
    /// The deterministic order used everywhere a total is split: floor, then flat number. The last flat in
    /// this order absorbs rounding remainders.
    /// </summary>
    public static IEnumerable<Flat> InLedgerOrder(this IEnumerable<Flat> flats) => flats
        .OrderBy(f => f.Floor)
        .ThenBy(f => f.FlatNumber.Length)
        .ThenBy(f => f.FlatNumber, StringComparer.OrdinalIgnoreCase)
        .ThenBy(f => f.Id);
}
