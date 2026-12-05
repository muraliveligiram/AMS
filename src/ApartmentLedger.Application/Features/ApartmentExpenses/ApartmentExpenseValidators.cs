using ApartmentLedger.Application.Common.Validation;
using FluentValidation;

namespace ApartmentLedger.Application.Features.ApartmentExpenses;

public sealed class ApartmentExpenseRequestValidator : AbstractValidator<ApartmentExpenseRequest>
{
    public ApartmentExpenseRequestValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Category is required.");
        RuleFor(x => x.Month).ValidMonth();
        RuleFor(x => x.Year).ValidYear();
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.BillReference).MaximumLength(100);
    }
}

public sealed class ApartmentExpenseLineRequestValidator : AbstractValidator<ApartmentExpenseLineRequest>
{
    public ApartmentExpenseLineRequestValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Category is required.");
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.BillReference).MaximumLength(100);
    }
}

public sealed class SaveMonthlyExpensesRequestValidator : AbstractValidator<SaveMonthlyExpensesRequest>
{
    public SaveMonthlyExpensesRequestValidator()
    {
        RuleFor(x => x.Month).ValidMonth();
        RuleFor(x => x.Year).ValidYear();
        RuleFor(x => x.Items).Must(i => i.Count <= 500).WithMessage("At most 500 line items per month.");
        RuleForEach(x => x.Items).SetValidator(new ApartmentExpenseLineRequestValidator());
        RuleFor(x => x).Must(x => !x.Items.Where(i => i.Id.HasValue).Select(i => i.Id!.Value).Intersect(x.DeletedIds).Any())
            .WithName("DeletedIds").WithMessage("A line item cannot be both updated and deleted.");
    }
}
