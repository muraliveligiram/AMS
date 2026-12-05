namespace ApartmentLedger.Application.Common.Interfaces;

/// <summary>Clock abstraction so "today" / "previous month" logic is testable.</summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    /// <summary>Today's date in the application's configured time zone (e.g. Asia/Kolkata).</summary>
    DateOnly Today { get; }
}
