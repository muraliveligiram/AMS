using ApartmentLedger.Application.Common.Interfaces;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ApartmentLedger.Api.Infrastructure;

public sealed class CurrentUserService(IHttpContextAccessor accessor) : ICurrentUserService
{
    private System.Security.Claims.ClaimsPrincipal? User => accessor.HttpContext?.User;

    public string? UserId => User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
    public string? Email => User?.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;
    public bool IsInRole(string role) => User?.IsInRole(role) == true;
}
