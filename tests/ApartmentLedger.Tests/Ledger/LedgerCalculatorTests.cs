using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Tests.Ledger;

public class LedgerCalculatorTests
{
    private static List<FlatShareInput> Flats(params decimal[] areas) =>
        areas.Select((a, i) => new FlatShareInput(i + 1, a)).ToList();

    [Fact]
    public void Equal_split_divides_evenly_when_possible()
    {
        var shares = LedgerCalculator.CalculateShares(45_000m, Flats(Enumerable.Repeat(1000m, 20).ToArray()), SplitMethod.Equal);

        Assert.Equal(20, shares.Count);
        Assert.All(shares, s => Assert.Equal(2_250m, s.Share));
        Assert.All(shares, s => Assert.Equal(0m, s.RoundingAdjustment));
    }

    [Fact]
    public void Equal_split_puts_positive_remainder_on_last_flat()
    {
        var shares = LedgerCalculator.CalculateShares(100m, Flats(1, 1, 1), SplitMethod.Equal);

        Assert.Equal([33.33m, 33.33m, 33.34m], shares.Select(s => s.Share));
        Assert.Equal(0.01m, shares[^1].RoundingAdjustment);
        Assert.Equal(100m, shares.Sum(s => s.Share));
    }

    [Fact]
    public void Equal_split_puts_negative_remainder_on_last_flat()
    {
        // 200 / 3 = 66.666… → 66.67 + 66.67 + 66.66
        var shares = LedgerCalculator.CalculateShares(200m, Flats(1, 1, 1), SplitMethod.Equal);

        Assert.Equal([66.67m, 66.67m, 66.66m], shares.Select(s => s.Share));
        Assert.Equal(-0.01m, shares[^1].RoundingAdjustment);
        Assert.Equal(200m, shares.Sum(s => s.Share));
    }

    [Fact]
    public void ByArea_split_is_proportional_to_area()
    {
        // 1000 + 1500 + 2500 = 5000 sq ft
        var shares = LedgerCalculator.CalculateShares(10_000m, Flats(1000, 1500, 2500), SplitMethod.ByArea);

        Assert.Equal([2_000m, 3_000m, 5_000m], shares.Select(s => s.Share));
    }

    [Fact]
    public void ByArea_split_rounds_and_sums_exactly_to_total()
    {
        var shares = LedgerCalculator.CalculateShares(81_234.57m, Flats(1150, 980, 1150, 980, 1320, 1050), SplitMethod.ByArea);

        Assert.Equal(81_234.57m, shares.Sum(s => s.Share));
        Assert.All(shares, s => Assert.Equal(s.Share, decimal.Round(s.Share, 2)));
        Assert.All(shares.Take(5), s => Assert.Equal(0m, s.RoundingAdjustment));
        Assert.True(Math.Abs(shares[^1].RoundingAdjustment) < 0.05m);
    }

    [Theory]
    [InlineData(SplitMethod.Equal)]
    [InlineData(SplitMethod.ByArea)]
    public void Shares_always_sum_to_total_for_many_random_totals(SplitMethod method)
    {
        var random = new Random(42);
        for (var i = 0; i < 500; i++)
        {
            var total = decimal.Round((decimal)random.NextDouble() * 500_000m, 2);
            var flats = Flats(Enumerable.Range(0, random.Next(1, 40)).Select(_ => (decimal)random.Next(400, 3000)).ToArray());

            var shares = LedgerCalculator.CalculateShares(total, flats, method);

            Assert.Equal(total, shares.Sum(s => s.Share));
        }
    }

    [Fact]
    public void Zero_total_gives_zero_shares()
    {
        var shares = LedgerCalculator.CalculateShares(0m, Flats(900, 1200), SplitMethod.ByArea);
        Assert.All(shares, s => Assert.Equal(0m, s.Share));
    }

    [Fact]
    public void Single_flat_pays_everything()
    {
        var shares = LedgerCalculator.CalculateShares(12_345.67m, Flats(800), SplitMethod.Equal);
        Assert.Equal(12_345.67m, Assert.Single(shares).Share);
    }

    [Fact]
    public void No_flats_returns_empty()
    {
        Assert.Empty(LedgerCalculator.CalculateShares(1000m, [], SplitMethod.Equal));
    }

    [Fact]
    public void ByArea_with_zero_area_throws()
    {
        Assert.Throws<BusinessRuleException>(() => LedgerCalculator.CalculateShares(1000m, Flats(1000, 0), SplitMethod.ByArea));
    }

    [Fact]
    public void Negative_total_throws()
    {
        Assert.Throws<BusinessRuleException>(() => LedgerCalculator.CalculateShares(-1m, Flats(1000), SplitMethod.Equal));
    }

    [Fact]
    public void Preserves_input_order_and_flat_ids()
    {
        var flats = new List<FlatShareInput> { new(30, 1), new(10, 1), new(20, 1) };
        var shares = LedgerCalculator.CalculateShares(10m, flats, SplitMethod.Equal);
        Assert.Equal([30, 10, 20], shares.Select(s => s.FlatId));
        Assert.Equal(3.34m, shares.Single(s => s.FlatId == 20).Share);
    }
}
