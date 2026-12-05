namespace ApartmentLedger.Domain.Enums;

/// <summary>How an apartment's common expenses are divided across its flats.</summary>
public enum SplitMethod
{
    /// <summary>Every flat pays the same share.</summary>
    Equal = 0,

    /// <summary>Each flat pays in proportion to its area (sq ft).</summary>
    ByArea = 1
}
