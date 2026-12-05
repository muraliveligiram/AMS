using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ApartmentLedger.Api.Controllers;

[Route("api/auth")]
public sealed class AuthController(IAuthService auth, ICurrentUserService currentUser) : ApiControllerBase
{
    /// <summary>Signs in. Returns an access token; the refresh token is set as an httpOnly cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(Policies.AuthRateLimit)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ClientIp, ct);
        RefreshTokenCookie.Set(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return result.Response;
    }

    /// <summary>Exchanges the refresh-token cookie for a new access token (and rotates the cookie).</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(Policies.AuthRateLimit)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        var token = RefreshTokenCookie.Read(Request);
        if (string.IsNullOrEmpty(token))
            throw new UnauthorizedException("Session expired. Please sign in again.");

        var result = await auth.RefreshAsync(token, ClientIp, ct);
        RefreshTokenCookie.Set(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return result.Response;
    }

    /// <summary>Revokes the refresh token and clears the cookie.</summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshTokenCookie.Read(Request), ct);
        RefreshTokenCookie.Clear(Response);
        return NoContent();
    }

    /// <summary>Changes the signed-in user's password and signs out their other sessions.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(currentUser.UserId!, request, RefreshTokenCookie.Read(Request), ct);
        return NoContent();
    }

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();
}
