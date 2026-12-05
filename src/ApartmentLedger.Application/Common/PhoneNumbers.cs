namespace ApartmentLedger.Application.Common;

/// <summary>
/// Phone numbers are stored as typed (e.g. "+91 98450 11111"). For login and uniqueness checks they are
/// compared by a key: digits only, keeping the last 10 so a country code or leading 0 doesn't matter.
/// </summary>
public static class PhoneNumbers
{
    public const int SignificantDigits = 10;

    /// <summary>Returns the comparison key, or null when the value holds no digits.</summary>
    public static string? Key(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return null;
        var digits = new string(phone.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 0) return null;
        return digits.Length > SignificantDigits ? digits[^SignificantDigits..] : digits;
    }

    public static bool SameNumber(string? a, string? b)
    {
        var ka = Key(a);
        return ka is not null && ka == Key(b);
    }
}
