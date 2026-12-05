namespace ApartmentLedger.Domain.Common;

/// <summary>Entities whose create/update metadata is stamped automatically by the DbContext.</summary>
public interface IAuditable
{
    DateTime CreatedAt { get; set; }
    string? CreatedBy { get; set; }
    DateTime? UpdatedAt { get; set; }
    string? UpdatedBy { get; set; }
}
