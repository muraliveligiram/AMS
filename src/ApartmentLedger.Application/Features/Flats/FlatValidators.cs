using FluentValidation;

namespace ApartmentLedger.Application.Features.Flats;

public sealed class FlatRequestValidator : AbstractValidator<FlatRequest>
{
    public FlatRequestValidator()
    {
        RuleFor(x => x.FlatNumber).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Floor).InclusiveBetween(-5, 200);
        RuleFor(x => x.AreaSqFt).GreaterThan(0).LessThan(100_000).PrecisionScale(10, 2, true);
    }
}

public sealed class BulkFlatRequestValidator : AbstractValidator<BulkFlatRequest>
{
    public BulkFlatRequestValidator()
    {
        RuleFor(x => x.From).GreaterThan(0);
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From).WithMessage("'To' must be greater than or equal to 'From'.");
        RuleFor(x => x).Must(x => x.To - x.From + 1 <= BulkFlatRequest.MaxFlats)
            .WithName("Range").WithMessage($"At most {BulkFlatRequest.MaxFlats} flats can be created at once.");
        RuleFor(x => x.Prefix).MaximumLength(10);
        RuleFor(x => x.Floor).InclusiveBetween(-5, 200).When(x => x.Floor.HasValue);
        RuleFor(x => x.AreaSqFt).GreaterThan(0).LessThan(100_000).PrecisionScale(10, 2, true);
    }
}
