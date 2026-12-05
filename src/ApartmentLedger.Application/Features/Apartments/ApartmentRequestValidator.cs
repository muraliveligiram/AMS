using FluentValidation;

namespace ApartmentLedger.Application.Features.Apartments;

public sealed class ApartmentRequestValidator : AbstractValidator<ApartmentRequest>
{
    public ApartmentRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Address).NotEmpty().MaximumLength(300);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.TotalFlats).InclusiveBetween(1, 5000);
        RuleFor(x => x.SplitMethod).IsInEnum();
    }
}
