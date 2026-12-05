using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Features.Water;

namespace ApartmentLedger.Tests.Water;

public class WaterCalculatorTests
{
    [Fact]
    public void Charges_are_proportional_to_liters_used()
    {
        // ₹12,000 for 30,000 L → ₹0.40 per liter.
        var bill = WaterCalculator.Calculate(12_000m, [new(1, 10_000m), new(2, 15_000m), new(3, 5_000m)]);

        Assert.Equal(0.4m, bill.RatePerLiter);
        Assert.Equal(30_000m, bill.TotalLiters);
        Assert.Equal([4_000m, 6_000m, 2_000m], bill.Charges.Select(c => c.Amount));
        Assert.Equal(0m, bill.Unallocated);
    }

    [Fact]
    public void Rounding_remainder_goes_to_the_last_flat_that_used_water()
    {
        // ₹1,000 ÷ 3 equal users = 333.333… each; flat 4 used nothing and must stay at ₹0.
        var bill = WaterCalculator.Calculate(1_000m, [new(1, 100m), new(2, 100m), new(3, 100m), new(4, 0m)]);

        Assert.Equal([333.33m, 333.33m, 333.34m, 0m], bill.Charges.Select(c => c.Amount));
        Assert.Equal(0.01m, bill.Charges[2].RoundingAdjustment);
        Assert.Equal(1_000m, bill.Charges.Sum(c => c.Amount));
    }

    [Fact]
    public void Nothing_is_charged_when_no_liters_were_recorded()
    {
        var bill = WaterCalculator.Calculate(5_000m, [new(1, 0m), new(2, 0m)]);

        Assert.Null(bill.RatePerLiter);
        Assert.All(bill.Charges, c => Assert.Equal(0m, c.Amount));
        Assert.Equal(5_000m, bill.Unallocated);
    }

    [Fact]
    public void Negative_consumption_is_rejected() =>
        Assert.Throws<BusinessRuleException>(() => WaterCalculator.Calculate(100m, [new(1, -1m)]));

    [Fact]
    public void Charges_always_sum_to_the_tanker_cost()
    {
        var random = new Random(42);
        for (var run = 0; run < 500; run++)
        {
            var cost = Math.Round((decimal)random.NextDouble() * 100_000m, 2);
            var usages = Enumerable.Range(1, random.Next(1, 40))
                .Select(i => new WaterUsage(i, random.Next(0, 4) == 0 ? 0 : Math.Round((decimal)random.NextDouble() * 50_000m, 2)))
                .ToList();
            if (usages.All(u => u.Liters == 0)) continue;

            var bill = WaterCalculator.Calculate(cost, usages);

            Assert.Equal(cost, bill.Charges.Sum(c => c.Amount));
            Assert.All(bill.Charges.Where(c => c.Liters == 0), c => Assert.Equal(0m, c.Amount));
        }
    }
}
