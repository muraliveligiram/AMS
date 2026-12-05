using FluentValidation;

namespace ApartmentLedger.Application.Common.Validation;

public static class ValidationRules
{
    public static IRuleBuilderOptions<T, int> ValidMonth<T>(this IRuleBuilder<T, int> rule) =>
        rule.InclusiveBetween(1, 12).WithMessage("Month must be between 1 and 12.");

    public static IRuleBuilderOptions<T, int> ValidYear<T>(this IRuleBuilder<T, int> rule) =>
        rule.InclusiveBetween(Models.MonthPeriod.MinYear, Models.MonthPeriod.MaxYear)
            .WithMessage($"Year must be between {Models.MonthPeriod.MinYear} and {Models.MonthPeriod.MaxYear}.");

    public static IRuleBuilderOptions<T, decimal> ValidAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0).WithMessage("Amount must be greater than zero.")
            .LessThanOrEqualTo(9_999_999_999_999_999.99m)
            .PrecisionScale(18, 2, ignoreTrailingZeros: true).WithMessage("Amount can have at most 2 decimal places.");

    public static IRuleBuilderOptions<T, string?> ValidPhone<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(20).Matches(@"^[0-9+\-\s()]*$").WithMessage("Phone may only contain digits, spaces and + - ( ).");
}

public static class ValidatorExtensions
{
    /// <summary>Validates and throws FluentValidation.ValidationException (→ 400 ProblemDetails) on failure.</summary>
    public static Task EnsureValidAsync<T>(this IValidator<T> validator, T instance, CancellationToken ct) =>
        validator.ValidateAndThrowAsync(instance, ct);
}
