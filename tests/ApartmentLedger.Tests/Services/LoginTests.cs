using ApartmentLedger.Application.Common;
using ApartmentLedger.Application.Features.Auth;

namespace ApartmentLedger.Tests.Services;

public class LoginTests
{
    [Theory]
    [InlineData("98450 11111", "9845011111")]
    [InlineData("+91 98450-11111", "9845011111")]
    [InlineData("09845011111", "9845011111")]
    [InlineData("(984) 501 1111", "9845011111")]
    [InlineData("12345", "12345")]
    public void Phone_key_ignores_formatting_and_country_code(string input, string expected) =>
        Assert.Equal(expected, PhoneNumbers.Key(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("+-()")]
    public void Phone_key_is_null_without_digits(string? input) => Assert.Null(PhoneNumbers.Key(input));

    [Fact]
    public void Same_number_matches_across_formats()
    {
        Assert.True(PhoneNumbers.SameNumber("+91 98450 11111", "9845011111"));
        Assert.False(PhoneNumbers.SameNumber("98450 11111", "98450 22222"));
        Assert.False(PhoneNumbers.SameNumber(null, null));
    }

    private static bool IsValid(LoginRequest r) => new LoginRequestValidator().Validate(r).IsValid;

    [Fact]
    public void Accepts_phone_or_email_login()
    {
        Assert.True(IsValid(new LoginRequest { Phone = "98450 11111", Password = "x" }));
        Assert.True(IsValid(new LoginRequest { Phone = "+91 9845011111", Password = "x" }));
        Assert.True(IsValid(new LoginRequest { Email = "ravi@ledger.local", Password = "x" }));
    }

    [Fact]
    public void Rejects_both_or_neither_identifier()
    {
        Assert.False(IsValid(new LoginRequest { Password = "x" }));
        Assert.False(IsValid(new LoginRequest { Phone = "9845011111", Email = "ravi@ledger.local", Password = "x" }));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("98450abcde")]
    public void Rejects_invalid_phone(string phone) =>
        Assert.False(IsValid(new LoginRequest { Phone = phone, Password = "x" }));

    [Fact]
    public void Rejects_bad_email_and_missing_password()
    {
        Assert.False(IsValid(new LoginRequest { Email = "not-an-email", Password = "x" }));
        Assert.False(IsValid(new LoginRequest { Phone = "9845011111", Password = "" }));
    }
}
