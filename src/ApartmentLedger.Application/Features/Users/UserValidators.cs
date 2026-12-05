using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Common;
using FluentValidation;

namespace ApartmentLedger.Application.Features.Users;

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Role).Must(Roles.IsValid).WithMessage("Role must be 'Admin', 'ApartmentAdmin' or 'FlatOwner'.");
        RuleFor(x => x.ApartmentIds).NotEmpty().When(x => x.Role == Roles.ApartmentAdmin)
            .WithMessage("Assign at least one apartment to an apartment admin.");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8);
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Role).Must(Roles.IsValid).WithMessage("Role must be 'Admin', 'ApartmentAdmin' or 'FlatOwner'.");
        RuleFor(x => x.ApartmentIds).NotEmpty().When(x => x.Role == Roles.ApartmentAdmin)
            .WithMessage("Assign at least one apartment to an apartment admin.");
    }
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8);
    }
}
