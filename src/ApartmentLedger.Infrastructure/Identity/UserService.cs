using ApartmentLedger.Application.Common;
using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Application.Features.Users;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using ApartmentLedger.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Infrastructure.Identity;

public sealed class UserService(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    ApplicationDbContext db,
    ICurrentUserService currentUser,
    IDateTimeProvider clock,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRequest> updateValidator,
    IValidator<ResetPasswordRequest> resetValidator) : IUserService
{
    public async Task<PagedResult<UserDto>> GetPagedAsync(UserQuery query, CancellationToken ct)
    {
        var users = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Role)) users = users.Where(u => u.Role == query.Role);
        if (query.IsActive is { } active) users = users.Where(u => u.IsActive == active);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            users = users.Where(u => u.FullName.Contains(s) || u.Email!.Contains(s) || (u.PhoneNumber != null && u.PhoneNumber.Contains(s)));
        }

        users = query.SortBy?.ToLowerInvariant() switch
        {
            "email" => users.OrderByDir(u => u.Email, query.Descending),
            "role" => users.OrderByDir(u => u.Role, query.Descending),
            "createdat" => users.OrderByDir(u => u.CreatedAt, query.Descending),
            "isactive" => users.OrderByDir(u => u.IsActive, query.Descending),
            _ => users.OrderByDir(u => u.FullName, query.Descending)
        };

        return await users.Select(Projection(db)).ToPagedResultAsync(query, ct);
    }

    public async Task<UserDto> GetByIdAsync(string id, CancellationToken ct) =>
        await db.Users.AsNoTracking().Where(u => u.Id == id).Select(Projection(db)).FirstOrDefaultAsync(ct)
        ?? throw NotFoundException.For("User", id);

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        await createValidator.EnsureValidAsync(request, ct);
        var email = request.Email.Trim();
        if (await userManager.FindByEmailAsync(email) is not null)
            throw new ConflictException($"A user with email '{email}' already exists.");
        await EnsurePhoneAvailableAsync(request.Phone, exceptUserId: null, ct);
        var apartmentIds = await ResolveApartmentIdsAsync(request.Role, request.ApartmentIds, ct);

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = request.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Role = request.Role,
            IsActive = true
        };

        await InTransactionAsync(async () =>
        {
            (await userManager.CreateAsync(user, request.Password)).ThrowIfFailed();
            await EnsureRoleExistsAsync(request.Role);
            (await userManager.AddToRoleAsync(user, request.Role)).ThrowIfFailed();
            await SetApartmentsAsync(user.Id, apartmentIds, ct);
        }, ct);

        return await GetByIdAsync(user.Id, ct);
    }

    public async Task<UserDto> UpdateAsync(string id, UpdateUserRequest request, CancellationToken ct)
    {
        await updateValidator.EnsureValidAsync(request, ct);
        var user = await userManager.FindByIdAsync(id) ?? throw NotFoundException.For("User", id);
        var email = request.Email.Trim();

        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            var other = await userManager.FindByEmailAsync(email);
            if (other is not null && other.Id != id)
                throw new ConflictException($"A user with email '{email}' already exists.");
        }
        if (!PhoneNumbers.SameNumber(user.PhoneNumber, request.Phone))
            await EnsurePhoneAvailableAsync(request.Phone, exceptUserId: id, ct);

        if (user.Role != request.Role)
            await GuardRoleChangeAsync(user, request.Role, ct);
        if (user.IsActive && !request.IsActive)
            await GuardDeactivationAsync(user, ct);
        var apartmentIds = await ResolveApartmentIdsAsync(request.Role, request.ApartmentIds, ct);

        await InTransactionAsync(async () =>
        {
            user.FullName = request.FullName.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
            user.Email = email;
            user.UserName = email;
            user.IsActive = request.IsActive;
            if (user.Role != request.Role)
            {
                (await userManager.RemoveFromRolesAsync(user, await userManager.GetRolesAsync(user))).ThrowIfFailed();
                await EnsureRoleExistsAsync(request.Role);
                (await userManager.AddToRoleAsync(user, request.Role)).ThrowIfFailed();
                user.Role = request.Role;
            }
            (await userManager.UpdateAsync(user)).ThrowIfFailed();
            await SetApartmentsAsync(id, apartmentIds, ct);
            if (!user.IsActive) await RevokeRefreshTokensAsync(id, ct);
        }, ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task<UserDto> SetActiveAsync(string id, bool isActive, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id) ?? throw NotFoundException.For("User", id);
        if (user.IsActive == isActive) return await GetByIdAsync(id, ct);
        if (!isActive) await GuardDeactivationAsync(user, ct);

        user.IsActive = isActive;
        (await userManager.UpdateAsync(user)).ThrowIfFailed();
        if (!isActive) await RevokeRefreshTokensAsync(id, ct);
        return await GetByIdAsync(id, ct);
    }

    public async Task ResetPasswordAsync(string id, ResetPasswordRequest request, CancellationToken ct)
    {
        await resetValidator.EnsureValidAsync(request, ct);
        var user = await userManager.FindByIdAsync(id) ?? throw NotFoundException.For("User", id);

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        (await userManager.ResetPasswordAsync(user, token, request.NewPassword)).ThrowIfFailed(nameof(request.NewPassword));
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        await RevokeRefreshTokensAsync(id, ct);
    }

    public async Task<IReadOnlyList<OwnerOptionDto>> GetOwnerOptionsAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.Role == Roles.FlatOwner)
            .OrderBy(u => u.FullName)
            .Select(u => new OwnerOptionDto(u.Id, u.FullName, u.Email ?? string.Empty))
            .ToListAsync(ct);

    /// <summary>The apartments to assign: the requested ones for an ApartmentAdmin (all must exist), none otherwise.</summary>
    private async Task<IReadOnlyList<int>> ResolveApartmentIdsAsync(string role, IEnumerable<int>? requested, CancellationToken ct)
    {
        if (role != Roles.ApartmentAdmin) return [];
        var wanted = (requested ?? []).Distinct().ToList();
        var existing = await db.Apartments.AsNoTracking().Where(a => wanted.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct);
        var missing = wanted.Except(existing).ToList();
        if (missing.Count > 0)
            throw new ValidationException([new FluentValidation.Results.ValidationFailure(
                nameof(CreateUserRequest.ApartmentIds), $"Apartment {string.Join(", ", missing)} was not found.")]);
        return wanted;
    }

    /// <summary>Replaces the user's apartment assignments with <paramref name="apartmentIds"/>.</summary>
    private async Task SetApartmentsAsync(string userId, IReadOnlyList<int> apartmentIds, CancellationToken ct)
    {
        var current = await db.ApartmentAdminAssignments.Where(a => a.UserId == userId).ToListAsync(ct);
        db.ApartmentAdminAssignments.RemoveRange(current.Where(a => !apartmentIds.Contains(a.ApartmentId)));
        var now = clock.UtcNow;
        foreach (var apartmentId in apartmentIds.Where(id => current.All(a => a.ApartmentId != id)))
            db.ApartmentAdminAssignments.Add(new ApartmentAdminAssignment
            {
                ApartmentId = apartmentId, UserId = userId, CreatedAt = now, CreatedBy = currentUser.Email ?? currentUser.UserId
            });
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Roles are seeded at startup only when seeding is on; create a missing one (e.g. a newly added role) on first use.</summary>
    private async Task EnsureRoleExistsAsync(string role)
    {
        if (!await roleManager.RoleExistsAsync(role))
            (await roleManager.CreateAsync(new IdentityRole(role))).ThrowIfFailed();
    }

    /// <summary>
    /// Runs several UserManager calls atomically. SQL Server is configured with retry-on-failure, which
    /// only allows explicit transactions inside the execution strategy (the whole unit is retried).
    /// </summary>
    private Task InTransactionAsync(Func<Task> work, CancellationToken ct) =>
        db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await work();
            await tx.CommitAsync(ct);
        });

    /// <summary>The mobile number is a login identifier, so no two accounts may share it.</summary>
    private async Task EnsurePhoneAvailableAsync(string? phone, string? exceptUserId, CancellationToken ct)
    {
        var key = PhoneNumbers.Key(phone);
        if (key is null) return;
        var phones = await db.Users.AsNoTracking()
            .Where(u => u.PhoneNumber != null && u.Id != exceptUserId)
            .Select(u => u.PhoneNumber)
            .ToListAsync(ct);
        if (phones.Any(p => PhoneNumbers.Key(p) == key))
            throw new ConflictException($"Another user already has the mobile number '{phone!.Trim()}'.");
    }

    private async Task GuardDeactivationAsync(ApplicationUser user, CancellationToken ct)
    {
        if (user.Id == currentUser.UserId)
            throw new BusinessRuleException("You cannot deactivate your own account.");
        if (user.Role == Roles.Admin && !await db.Users.AnyAsync(u => u.Id != user.Id && u.IsActive && u.Role == Roles.Admin, ct))
            throw new BusinessRuleException("At least one active admin is required.");
    }

    private async Task GuardRoleChangeAsync(ApplicationUser user, string newRole, CancellationToken ct)
    {
        if (user.Role == Roles.Admin)
        {
            if (user.Id == currentUser.UserId)
                throw new BusinessRuleException("You cannot remove your own Admin role.");
            if (!await db.Users.AnyAsync(u => u.Id != user.Id && u.IsActive && u.Role == Roles.Admin, ct))
                throw new BusinessRuleException("At least one active admin is required.");
        }
        if (user.Role == Roles.FlatOwner && newRole != Roles.FlatOwner &&
            await db.FlatOwners.AnyAsync(o => o.UserId == user.Id && o.OwnershipEndDate == null, ct))
            throw new BusinessRuleException("This user currently owns flats. End or reassign those ownerships before changing the role.");
    }

    private Task RevokeRefreshTokensAsync(string userId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        return db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private static System.Linq.Expressions.Expression<Func<ApplicationUser, UserDto>> Projection(ApplicationDbContext db) => u =>
        new UserDto(u.Id, u.FullName, u.Email ?? string.Empty, u.PhoneNumber, u.Role, u.IsActive, u.CreatedAt,
            db.FlatOwners.Count(o => o.UserId == u.Id && o.OwnershipEndDate == null),
            db.ApartmentAdminAssignments
                .Where(a => a.UserId == u.Id && !a.Apartment!.IsDeleted)
                .OrderBy(a => a.Apartment!.Name)
                .Select(a => new UserApartmentDto(a.ApartmentId, a.Apartment!.Name))
                .ToList());
}
