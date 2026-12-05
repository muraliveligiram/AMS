namespace ApartmentLedger.Domain.Entities;

/// <summary>Gives a user with the ApartmentAdmin role access to one apartment. A user may manage several.</summary>
public class ApartmentAdminAssignment
{
    public int ApartmentId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? CreatedBy { get; set; }

    public Apartment? Apartment { get; set; }
    public ApplicationUser? User { get; set; }
}
