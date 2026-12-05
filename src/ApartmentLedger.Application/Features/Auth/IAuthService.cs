namespace ApartmentLedger.Application.Features.Auth;

public interface IAuthService
{
    Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct);

    /// <summary>Rotates the refresh token: the presented token is revoked and a new pair is issued.</summary>
    Task<AuthResult> RefreshAsync(string refreshToken, string? ipAddress, CancellationToken ct);

    Task LogoutAsync(string? refreshToken, CancellationToken ct);

    /// <summary>Changes the password and revokes every refresh token except <paramref name="currentRefreshToken"/>.</summary>
    Task ChangePasswordAsync(string userId, ChangePasswordRequest request, string? currentRefreshToken, CancellationToken ct);
}
