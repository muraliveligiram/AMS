using ApartmentLedger.Application.Common.Interfaces;
using Microsoft.Extensions.Options;

namespace ApartmentLedger.Infrastructure.Services;

public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>IANA or Windows time-zone id used to decide what "today" (and "previous month") means.</summary>
    public string TimeZoneId { get; set; } = "Asia/Kolkata";
}

public sealed class DateTimeProvider(TimeProvider timeProvider, IOptions<AppOptions> options) : IDateTimeProvider
{
    private readonly TimeZoneInfo _zone = ResolveZone(options.Value.TimeZoneId);

    public DateTime UtcNow => timeProvider.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _zone));

    private static TimeZoneInfo ResolveZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }
}
