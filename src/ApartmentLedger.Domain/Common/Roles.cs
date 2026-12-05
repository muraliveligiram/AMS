namespace ApartmentLedger.Domain.Common;

/// <summary>Application role names (stored as ASP.NET Core Identity roles).</summary>
public static class Roles
{
    /// <summary>Full access to every apartment, users and categories.</summary>
    public const string Admin = "Admin";

    /// <summary>Manages flats, owners, expenses and payments of the apartments assigned to them only.</summary>
    public const string ApartmentAdmin = "ApartmentAdmin";

    /// <summary>Read-only access to the statements of the flats they own.</summary>
    public const string FlatOwner = "FlatOwner";

    public static readonly IReadOnlyList<string> All = [Admin, ApartmentAdmin, FlatOwner];

    public static bool IsValid(string? role) => role is Admin or ApartmentAdmin or FlatOwner;
}
