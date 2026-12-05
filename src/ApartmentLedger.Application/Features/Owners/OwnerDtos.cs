namespace ApartmentLedger.Application.Features.Owners;

public sealed record FlatOwnerDto(
    int Id, int FlatId, string UserId, string UserEmail, string OwnerName, string? Phone, string? Email,
    DateOnly OwnershipStartDate, DateOnly? OwnershipEndDate, bool IsCurrent);

/// <summary>Current owner (if any) plus the full ownership history, newest first.</summary>
public sealed record FlatOwnershipDto(int FlatId, string FlatNumber, int ApartmentId, FlatOwnerDto? Current, IReadOnlyList<FlatOwnerDto> History);

/// <summary>
/// Assigns a (new) owner. If the flat already has a current owner, that ownership is closed with
/// OwnershipEndDate = OwnershipStartDate − 1 day, preserving history.
/// OwnerName / Phone / Email default to the linked user account's values when omitted.
/// </summary>
public class AssignOwnerRequest
{
    public string UserId { get; set; } = string.Empty;
    public string? OwnerName { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateOnly OwnershipStartDate { get; set; }
}

/// <summary>Corrects the current owner's details (does not change who the owner is).</summary>
public class UpdateOwnerRequest
{
    public string OwnerName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public DateOnly OwnershipStartDate { get; set; }
}

public class EndOwnershipRequest
{
    public DateOnly OwnershipEndDate { get; set; }
}
