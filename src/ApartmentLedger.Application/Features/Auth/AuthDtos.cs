namespace ApartmentLedger.Application.Features.Auth;

/// <summary>Sign in with either a mobile number or an email address (exactly one of them) and a password.</summary>
public class LoginRequest
{
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public sealed record AuthUserDto(string Id, string FullName, string Email, string Role);

/// <summary>Body returned to the client. The refresh token is NOT included – it travels in an httpOnly cookie.</summary>
public sealed record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, AuthUserDto User);

/// <summary>Internal result of login/refresh: the response body plus the raw refresh token for the cookie.</summary>
public sealed record AuthResult(AuthResponse Response, string RefreshToken, DateTime RefreshTokenExpiresAt);
