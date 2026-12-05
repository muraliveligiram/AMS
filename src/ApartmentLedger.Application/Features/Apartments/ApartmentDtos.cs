using ApartmentLedger.Domain.Enums;

namespace ApartmentLedger.Application.Features.Apartments;

public sealed record ApartmentDto(
    int Id, string Name, string Address, string City, int TotalFlats, SplitMethod SplitMethod,
    int RegisteredFlats, DateTime CreatedAt);

/// <summary>Used for both create and update.</summary>
public class ApartmentRequest
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public int TotalFlats { get; set; }
    public SplitMethod SplitMethod { get; set; } = SplitMethod.Equal;
}
