using ApartmentLedger.Application.Common.Models;

namespace ApartmentLedger.Application.Features.Users;

/// <param name="Apartments">The apartments an ApartmentAdmin manages; empty for other roles.</param>
public sealed record UserDto(
    string Id, string FullName, string Email, string? Phone, string Role, bool IsActive, DateTime CreatedAt, int OwnedFlatCount,
    IReadOnlyList<UserApartmentDto> Apartments);

public sealed record UserApartmentDto(int Id, string Name);

/// <summary>A flat-owner account offered when assigning an owner to a flat.</summary>
public sealed record OwnerOptionDto(string Id, string FullName, string Email);

public class UserQuery : PagedRequest
{
    /// <summary>Optional filter: "Admin", "ApartmentAdmin" or "FlatOwner".</summary>
    public string? Role { get; set; }

    public bool? IsActive { get; set; }
}

public class CreateUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Role { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;

    /// <summary>Required (at least one) for the ApartmentAdmin role; ignored for other roles.</summary>
    public List<int> ApartmentIds { get; set; } = [];
}

public class UpdateUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    /// <summary>Required (at least one) for the ApartmentAdmin role; ignored for other roles. Replaces the current list.</summary>
    public List<int> ApartmentIds { get; set; } = [];
}

public class ResetPasswordRequest
{
    public string NewPassword { get; set; } = string.Empty;
}
