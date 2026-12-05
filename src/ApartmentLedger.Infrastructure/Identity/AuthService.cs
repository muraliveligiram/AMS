using ApartmentLedger.Application.Common;
using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Application.Features.Auth;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApartmentLedger.Infrastructure.Identity;

public sealed class AuthService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext db,
    ITokenService tokens,
    IDateTimeProvider clock,
    IValidator<LoginRequest> loginValidator,
    IValidator<ChangePasswordRequest> changePasswordValidator,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<AuthResult> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct)
    {
        await loginValidator.EnsureValidAsync(request, ct);

        var byPhone = !string.IsNullOrWhiteSpace(request.Phone);
        var invalidCredentials = byPhone ? "Invalid mobile number or password." : "Invalid email or password.";

        var user = byPhone
            ? await FindByPhoneAsync(request.Phone!, ct)
            : await userManager.FindByEmailAsync(request.Email!.Trim());
        if (user is null)
            throw new UnauthorizedException(invalidCredentials);

        if (await userManager.IsLockedOutAsync(user))
            throw new UnauthorizedException("This account is temporarily locked after too many failed attempts. Try again later.");

        if (!await userManager.CheckPasswordAsync(user, request.Password))
        {
            await userManager.AccessFailedAsync(user);
            logger.LogWarning("Failed login for user {UserId}", user.Id);
            throw new UnauthorizedException(invalidCredentials);
        }

        if (!user.IsActive)
            throw new UnauthorizedException("This account has been deactivated. Contact the administrator.");

        await userManager.ResetAccessFailedCountAsync(user);
        await PruneOldTokensAsync(user.Id, ct);

        logger.LogInformation("User {UserId} logged in", user.Id);
        return await IssueAsync(user, ipAddress, previous: null, ct);
    }

    public async Task<AuthResult> RefreshAsync(string refreshToken, string? ipAddress, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException("Session expired. Please sign in again.");

        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        var now = clock.UtcNow;

        if (stored?.User is null || !stored.IsActive(now) || !stored.User.IsActive)
        {
            if (stored is { RevokedAt: not null, ReplacedByTokenHash: not null })
                logger.LogWarning("Reuse of rotated refresh token for user {UserId}", stored.UserId);
            throw new UnauthorizedException("Session expired. Please sign in again.");
        }

        return await IssueAsync(stored.User, ipAddress, stored, ct);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return;
        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is { RevokedAt: null })
        {
            stored.RevokedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task ChangePasswordAsync(string userId, ChangePasswordRequest request, string? currentRefreshToken, CancellationToken ct)
    {
        await changePasswordValidator.EnsureValidAsync(request, ct);
        var user = await userManager.FindByIdAsync(userId) ?? throw NotFoundException.For("User", userId);

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded && result.Errors.Any(e => e.Code == "PasswordMismatch"))
            throw new ValidationException([new FluentValidation.Results.ValidationFailure(nameof(request.CurrentPassword), "The current password is incorrect.")]);
        result.ThrowIfFailed(nameof(request.NewPassword));

        // Sign out every other session.
        var keepHash = string.IsNullOrWhiteSpace(currentRefreshToken) ? null : tokens.Hash(currentRefreshToken);
        var now = clock.UtcNow;
        await db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.TokenHash != keepHash)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        logger.LogInformation("User {UserId} changed their password", userId);
    }

    private async Task<AuthResult> IssueAsync(ApplicationUser user, string? ipAddress, RefreshToken? previous, CancellationToken ct)
    {
        var (access, accessExpires) = tokens.CreateAccessToken(user);
        var (raw, hash, refreshExpires) = tokens.CreateRefreshToken();

        if (previous is not null)
        {
            previous.RevokedAt = clock.UtcNow;
            previous.ReplacedByTokenHash = hash;
        }

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hash,
            CreatedAt = clock.UtcNow,
            ExpiresAt = refreshExpires,
            CreatedByIp = ipAddress
        });
        await db.SaveChangesAsync(ct);

        var dto = new AuthUserDto(user.Id, user.FullName, user.Email ?? string.Empty, user.Role);
        return new AuthResult(new AuthResponse(access, accessExpires, dto), raw, refreshExpires);
    }

    /// <summary>
    /// Finds the account whose phone matches (ignoring formatting and country code). Phones are stored as typed,
    /// so candidates are compared in memory; the user table of one apartment block is small.
    /// </summary>
    private async Task<ApplicationUser?> FindByPhoneAsync(string phone, CancellationToken ct)
    {
        var key = PhoneNumbers.Key(phone);
        var candidates = await db.Users.AsNoTracking()
            .Where(u => u.PhoneNumber != null)
            .Select(u => new { u.Id, u.PhoneNumber })
            .ToListAsync(ct);
        var matches = candidates.Where(c => PhoneNumbers.Key(c.PhoneNumber) == key).ToList();

        if (matches.Count > 1)
        {
            logger.LogWarning("Phone login matched {Count} accounts", matches.Count);
            throw new UnauthorizedException("This mobile number is linked to more than one account. Sign in with your email address instead.");
        }
        return matches.Count == 1 ? await userManager.FindByIdAsync(matches[0].Id) : null;
    }

    /// <summary>Removes the user's refresh tokens that expired or were revoked more than a day ago.</summary>
    private Task PruneOldTokensAsync(string userId, CancellationToken ct)
    {
        var cutoff = clock.UtcNow.AddDays(-1);
        return db.RefreshTokens
            .Where(t => t.UserId == userId && (t.ExpiresAt < cutoff || t.RevokedAt < cutoff))
            .ExecuteDeleteAsync(ct);
    }
}
