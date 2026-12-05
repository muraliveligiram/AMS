using ApartmentLedger.Application.Common.Validation;
using FluentValidation;

namespace ApartmentLedger.Application.Features.Owners;

public sealed class AssignOwnerRequestValidator : AbstractValidator<AssignOwnerRequest>
{
    public AssignOwnerRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Select the owner's user account.");
        RuleFor(x => x.OwnerName).MaximumLength(150);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.OwnershipStartDate).NotEqual(default(DateOnly)).WithMessage("Ownership start date is required.");
    }
}

public sealed class UpdateOwnerRequestValidator : AbstractValidator<UpdateOwnerRequest>
{
    public UpdateOwnerRequestValidator()
    {
        RuleFor(x => x.OwnerName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Phone).ValidPhone();
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.OwnershipStartDate).NotEqual(default(DateOnly)).WithMessage("Ownership start date is required.");
    }
}
