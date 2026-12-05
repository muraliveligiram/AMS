using ApartmentLedger.Domain.Common;
using Microsoft.AspNetCore.Identity;

namespace ApartmentLedger.Domain.Entities;

/// <summary>
/// Login account (ASP.NET Core Identity). The role is stored in Identity's role tables; <see cref="Role"/>
/// is a denormalised copy kept in sync by the user service so lists can be filtered without joins.
/// </summary>
public class ApplicationUser : IdentityUser, IAuditable
{
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = Roles.FlatOwner;
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }

    public ICollection<FlatOwner> Ownerships { get; set; } = new List<FlatOwner>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    /// <summary>Apartments this user manages (ApartmentAdmin role only).</summary>
    public ICollection<ApartmentAdminAssignment> ManagedApartments { get; set; } = new List<ApartmentAdminAssignment>();
}
