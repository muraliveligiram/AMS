using ApartmentLedger.Application.Common.Exceptions;

namespace ApartmentLedger.Application.Common.Models;

/// <summary>A calendar month (Month 1–12, Year).</summary>
public readonly record struct MonthPeriod(int Year, int Month)
{
    public const int MinYear = 2000;
    public const int MaxYear = 2100;

    public static MonthPeriod From(int? year, int? month)
    {
        if (year is null || month is null)
            throw new BusinessRuleException("Both month and year are required.");
        if (month is < 1 or > 12)
            throw new BusinessRuleException("Month must be between 1 and 12.");
        if (year is < MinYear or > MaxYear)
            throw new BusinessRuleException($"Year must be between {MinYear} and {MaxYear}.");
        return new MonthPeriod(year.Value, month.Value);
    }

    /// <summary>The month before the one containing <paramref name="today"/>.</summary>
    public static MonthPeriod PreviousOf(DateOnly today)
    {
        var prev = today.AddMonths(-1);
        return new MonthPeriod(prev.Year, prev.Month);
    }

    public DateOnly FirstDay => new(Year, Month, 1);
    public DateOnly LastDay => FirstDay.AddMonths(1).AddDays(-1);
}
