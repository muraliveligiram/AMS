using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Payments;

public sealed class PaymentRequestValidator : AbstractValidator<PaymentRequest>
{
    public PaymentRequestValidator(IDateTimeProvider clock)
    {
        RuleFor(x => x.Month).ValidMonth();
        RuleFor(x => x.Year).ValidYear();
        RuleFor(x => x).Must(x => x.Year * 12 + x.Month <= clock.Today.Year * 12 + clock.Today.Month)
            .WithName("Month").WithMessage("Payments can't be recorded for a future month.");
        RuleFor(x => x.Amount).ValidAmount();
        RuleFor(x => x.PaidOn).NotEqual(default(DateOnly)).WithMessage("Payment date is required.")
            .LessThanOrEqualTo(_ => clock.Today).WithMessage("Payment date can't be in the future.");
        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.Reference).MaximumLength(100);
        RuleFor(x => x.Notes).MaximumLength(500);
    }
}

public interface IPaymentService
{
    Task<MonthlyPaymentsDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct);
    Task<SpareFundDto> GetSpareFundAsync(int apartmentId, CancellationToken ct);
    Task<PaymentDto> CreateAsync(int flatId, PaymentRequest request, CancellationToken ct);
    Task<PaymentDto> UpdateAsync(int flatId, int id, PaymentRequest request, CancellationToken ct);
    Task DeleteAsync(int flatId, int id, CancellationToken ct);
}

/// <summary>
/// Records flat payments and settles them against the ledger. Each flat has a running account: a
/// month's unpaid balance is carried into the next month as arrears, and a later payment clears the
/// oldest arrears first. Dues and positions are always derived from <see cref="ILedgerService"/>, so if
/// expenses or payments change, balances and spare-fund credits are recalculated automatically
/// (nothing derived is stored).
/// </summary>
public sealed class PaymentService(IApplicationDbContext db, ILedgerService ledger, IValidator<PaymentRequest> validator) : IPaymentService
{
    public async Task<MonthlyPaymentsDto> GetMonthAsync(int apartmentId, int? month, int? year, CancellationToken ct)
    {
        var period = MonthPeriod.From(year, month);
        var monthLedger = await ledger.GetApartmentLedgerAsync(apartmentId, period.Month, period.Year, ct);
        var flatIds = monthLedger.Flats.Select(f => f.FlatId).ToList();

        var payments = await db.Payments.AsNoTracking()
            .Where(p => flatIds.Contains(p.FlatId) && p.Month == period.Month && p.Year == period.Year)
            .OrderBy(p => p.PaidOn).ThenBy(p => p.Id)
            .Select(Projection)
            .ToListAsync(ct);
        var byFlat = payments.ToLookup(p => p.FlatId);

        // One pass over the history serves both the month's running positions and the all-time spare fund.
        var positions = await ledger.GetAccountPositionsAsync(apartmentId, period, ct);
        var thisMonth = positions.Where(p => p.Period == period).ToDictionary(p => p.FlatId, p => p.Position);

        var rows = monthLedger.Flats.Select(f =>
        {
            var flatPayments = byFlat[f.FlatId].ToList();
            var position = thisMonth.GetValueOrDefault(f.FlatId) ?? PaymentCalculator.Settle(f.TotalDue, flatPayments.Sum(p => p.Amount));
            return new FlatPaymentRowDto(f.FlatId, f.FlatNumber, f.OwnerName, position.PreviousArrears, position.TotalDue, position.TotalPayable,
                position.AmountPaid, position.BalanceDue, position.ExtraAmount, position.Status, flatPayments);
        }).ToList();

        var spare = ToSpareFundEntries(positions);

        return new MonthlyPaymentsDto(
            apartmentId, monthLedger.ApartmentName, period.Month, period.Year,
            rows.Sum(r => r.PreviousArrears), rows.Sum(r => r.TotalDue), rows.Sum(r => r.TotalPayable),
            rows.Sum(r => r.AmountPaid), rows.Sum(r => r.BalanceDue), rows.Sum(r => r.ExtraAmount),
            spare.Sum(e => e.ExtraAmount),
            rows.Count(r => r.Status is PaymentStatus.Paid or PaymentStatus.Overpaid),
            rows.Count(r => r.Status == PaymentStatus.Partial),
            rows.Count(r => r.Status == PaymentStatus.Unpaid),
            rows);
    }

    public async Task<SpareFundDto> GetSpareFundAsync(int apartmentId, CancellationToken ct)
    {
        var apartment = await db.Apartments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == apartmentId, ct)
                        ?? throw NotFoundException.For("Apartment", apartmentId);
        var entries = ToSpareFundEntries(await ledger.GetAccountPositionsAsync(apartmentId, null, ct));
        return new SpareFundDto(apartmentId, apartment.Name, entries.Sum(e => e.ExtraAmount), entries);
    }

    public async Task<PaymentDto> CreateAsync(int flatId, PaymentRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        if (!await db.Flats.AnyAsync(f => f.Id == flatId, ct))
            throw NotFoundException.For("Flat", flatId);

        var payment = new Payment { FlatId = flatId };
        Apply(payment, request);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        return await GetAsync(payment.Id, ct);
    }

    public async Task<PaymentDto> UpdateAsync(int flatId, int id, PaymentRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.Id == id && p.FlatId == flatId, ct)
                      ?? throw NotFoundException.For("Payment", id);
        Apply(payment, request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteAsync(int flatId, int id, CancellationToken ct)
    {
        var payment = await db.Payments.FirstOrDefaultAsync(p => p.Id == id && p.FlatId == flatId, ct)
                      ?? throw NotFoundException.For("Payment", id);
        db.Payments.Remove(payment);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Every (flat, month) where payments exceeded arrears + the month's due, newest first.</summary>
    private static List<SpareFundEntryDto> ToSpareFundEntries(IEnumerable<FlatMonthPosition> positions) =>
        positions
            .Where(p => p.Position.ExtraAmount > 0)
            .Select(p => new SpareFundEntryDto(p.Period.Month, p.Period.Year, p.FlatId, p.FlatNumber,
                p.Position.PreviousArrears, p.Position.TotalDue, p.Position.AmountPaid, p.Position.ExtraAmount))
            .OrderByDescending(e => e.Year).ThenByDescending(e => e.Month)
            .ThenBy(e => e.FlatNumber.Length).ThenBy(e => e.FlatNumber)
            .ToList();

    private async Task<PaymentDto> GetAsync(int id, CancellationToken ct) =>
        await db.Payments.AsNoTracking().Where(p => p.Id == id).Select(Projection).FirstAsync(ct);

    private static void Apply(Payment p, PaymentRequest r)
    {
        p.Month = r.Month;
        p.Year = r.Year;
        p.Amount = decimal.Round(r.Amount, 2);
        p.PaidOn = r.PaidOn;
        p.Mode = r.Mode;
        p.Reference = string.IsNullOrWhiteSpace(r.Reference) ? null : r.Reference.Trim();
        p.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
    }

    private static readonly System.Linq.Expressions.Expression<Func<Payment, PaymentDto>> Projection = p =>
        new PaymentDto(p.Id, p.FlatId, p.Month, p.Year, p.Amount, p.PaidOn, p.Mode, p.Reference, p.Notes, p.CreatedBy, p.CreatedAt);
}
