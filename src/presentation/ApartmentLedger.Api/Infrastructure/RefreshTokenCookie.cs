namespace ApartmentLedger.Api.Infrastructure;

/// <summary>
/// The refresh token lives in an httpOnly cookie scoped to /api/auth, so JavaScript can never read it
/// and it is only sent to the auth endpoints. The access token stays in browser memory.
/// </summary>
public static class RefreshTokenCookie
{
    public const string Name = "al_refresh_token";
    private const string Path = "/api/auth";

    public static void Set(HttpResponse response, string token, DateTime expiresAt) =>
        response.Cookies.Append(Name, token, Options(response.HttpContext.Request, expiresAt));

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Clear(HttpResponse response) =>
        response.Cookies.Delete(Name, Options(response.HttpContext.Request, null));

    private static CookieOptions Options(HttpRequest request, DateTime? expiresAt) => new()
    {
        HttpOnly = true,
        Secure = request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = Path,
        Expires = expiresAt is null ? null : new DateTimeOffset(expiresAt.Value, TimeSpan.Zero),
        IsEssential = true
    };
}
