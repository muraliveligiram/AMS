using ApartmentLedger.Application.Common.Validation;
using FluentValidation;

namespace ApartmentLedger.Application.Features.Water;

public sealed class WaterTankerLineRequestValidator : AbstractValidator<WaterTankerLineRequest>
{
    public WaterTankerLineRequestValidator()
    {
        RuleFor(x => x.TankerCount).InclusiveBetween(1, 10_000).WithMessage("Number of tankers must be between 1 and 10,000.");
        RuleFor(x => x.PricePerTanker).ValidAmount();
        RuleFor(x => x.Description).MaximumLength(200);
    }
}

public sealed class WaterReadingLineRequestValidator : AbstractValidator<WaterReadingLineRequest>
{
    private const decimal MaxReading = 999_999_999_999.99m;

    public WaterReadingLineRequestValidator()
    {
        RuleFor(x => x.FlatId).GreaterThan(0);
        RuleFor(x => x.OpeningReading!.Value)
            .GreaterThanOrEqualTo(0).WithMessage("Opening reading cannot be negative.")
            .LessThanOrEqualTo(MaxReading)
            .PrecisionScale(14, 2, ignoreTrailingZeros: true).WithMessage("Readings can have at most 2 decimal places.")
            .OverridePropertyName(nameof(WaterReadingLineRequest.OpeningReading))
            .When(x => x.OpeningReading.HasValue);
        RuleFor(x => x.ClosingReading!.Value)
            .GreaterThanOrEqualTo(0).WithMessage("Closing reading cannot be negative.")
            .LessThanOrEqualTo(MaxReading)
            .PrecisionScale(14, 2, ignoreTrailingZeros: true).WithMessage("Readings can have at most 2 decimal places.")
            .OverridePropertyName(nameof(WaterReadingLineRequest.ClosingReading))
            .When(x => x.ClosingReading.HasValue);
        RuleFor(x => x.OpeningReading)
            .NotNull().WithMessage("Enter the opening reading before the closing reading.")
            .When(x => x.ClosingReading.HasValue);
        RuleFor(x => x.ClosingReading)
            .GreaterThanOrEqualTo(x => x.OpeningReading).WithMessage("Closing reading cannot be less than the opening reading.")
            .When(x => x.ClosingReading.HasValue && x.OpeningReading.HasValue);
    }
}

public sealed class SaveMonthlyWaterRequestValidator : AbstractValidator<SaveMonthlyWaterRequest>
{
    public SaveMonthlyWaterRequestValidator()
    {
        RuleFor(x => x.Month).ValidMonth();
        RuleFor(x => x.Year).ValidYear();
        RuleFor(x => x.Tankers).Must(t => t.Count <= 200).WithMessage("At most 200 tanker lines per month.");
        RuleForEach(x => x.Tankers).SetValidator(new WaterTankerLineRequestValidator());
        RuleFor(x => x.Readings).Must(r => r.Count <= 2000).WithMessage("Too many readings.");
        RuleForEach(x => x.Readings).SetValidator(new WaterReadingLineRequestValidator());
        RuleFor(x => x.Readings).Must(r => r.Select(l => l.FlatId).Distinct().Count() == r.Count)
            .WithMessage("Each flat may appear only once.");
        RuleFor(x => x).Must(x => !x.Tankers.Where(t => t.Id.HasValue).Select(t => t.Id!.Value).Intersect(x.DeletedTankerIds).Any())
            .WithName("DeletedTankerIds").WithMessage("A tanker line cannot be both updated and deleted.");
    }
}
