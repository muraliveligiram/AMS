using System.Globalization;
using ApartmentLedger.Application.Common.Security;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ApartmentLedger.Api.Infrastructure;

/// <summary>
/// Global filter: any route value named <c>apartmentId</c> or <c>flatId</c> must belong to an apartment the
/// caller may manage (see <see cref="IApartmentAccess"/>), otherwise the request fails with 403. Name every
/// apartment or flat route parameter this way so new endpoints are covered automatically.
/// </summary>
public sealed class ApartmentScopeFilter(IApartmentAccess access) : IAsyncActionFilter
{
    public const string ApartmentRouteKey = "apartmentId";
    public const string FlatRouteKey = "flatId";

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var ct = context.HttpContext.RequestAborted;
        if (TryGetInt(context, ApartmentRouteKey) is { } apartmentId)
            await access.EnsureApartmentAsync(apartmentId, ct);
        if (TryGetInt(context, FlatRouteKey) is { } flatId)
            await access.EnsureFlatAsync(flatId, ct);
        await next();
    }

    private static int? TryGetInt(ActionExecutingContext context, string key) =>
        context.RouteData.Values.TryGetValue(key, out var raw) &&
        int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
}
