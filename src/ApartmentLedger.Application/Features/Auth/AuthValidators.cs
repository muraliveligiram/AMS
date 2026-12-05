using ApartmentLedger.Application.Common;
using FluentValidation;

namespace ApartmentLedger.Application.Features.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x)
            .Must(x => string.IsNullOrWhiteSpace(x.Phone) != string.IsNullOrWhiteSpace(x.Email))
            .WithName("Login")
            .WithMessage("Enter either a mobile number or an email address.");
        When(x => !string.IsNullOrWhiteSpace(x.Phone), () =>
            RuleFor(x => x.Phone)
                .MaximumLength(20)
                .Matches(@"^[0-9+\-\s()]*$").WithMessage("Mobile number may only contain digits, spaces and + - ( ).")
                .Must(p => PhoneNumbers.Key(p)?.Length == PhoneNumbers.SignificantDigits)
                .WithMessage($"Enter a {PhoneNumbers.SignificantDigits}-digit mobile number."));
        When(x => !string.IsNullOrWhiteSpace(x.Email), () => RuleFor(x => x.Email).EmailAddress());
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8)
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must differ from the current password.");
    }
}
