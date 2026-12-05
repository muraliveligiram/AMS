namespace ApartmentLedger.Domain.Common;

/// <summary>Entities that are never physically removed; deletes set <see cref="IsDeleted"/> instead.</summary>
public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
    string? DeletedBy { get; set; }
}
