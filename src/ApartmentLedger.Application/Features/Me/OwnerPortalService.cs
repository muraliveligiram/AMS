using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Ledger;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Me;

public sealed record MyFlatDto(int FlatId, string FlatNumber, int Floor, decimal AreaSqFt, int ApartmentId, string ApartmentName, DateOnly OwnershipStartDate);

/// <summary>
/// Read-only endpoints for flat owners. Every method is scoped to <paramref name="userId"/>:
/// an owner can only ever see flats they currently own.
/// </summary>
public interface IOwnerPortalService
{
    Task<IReadOnlyList<MyFlatDto>> GetMyFlatsAsync(string userId, CancellationToken ct);

    /// <summary>
    /// Month/year default to the previous calendar month (relative to today) when omitted.
    /// flatId defaults to the owner's first flat. Throws <see cref="ForbiddenAccessException"/>
    /// when the flat is not currently owned by the user.
    /// </summary>
    Task<FlatLedgerDto> GetMyLedgerAsync(string userId, int? flatId, int? month, int? year, CancellationToken ct);
}

public sealed class OwnerPortalService(IApplicationDbContext db, ILedgerService ledger, IDateTimeProvider clock) : IOwnerPortalService
{
    public async Task<IReadOnlyList<MyFlatDto>> GetMyFlatsAsync(string userId, CancellationToken ct) =>
        await db.FlatOwners.AsNoTracking()
            .Where(o => o.UserId == userId && o.OwnershipEndDate == null && !o.Flat!.IsDeleted && !o.Flat.Apartment!.IsDeleted)
            .OrderBy(o => o.Flat!.Apartment!.Name).ThenBy(o => o.Flat!.FlatNumber.Length).ThenBy(o => o.Flat!.FlatNumber)
            .Select(o => new MyFlatDto(o.FlatId, o.Flat!.FlatNumber, o.Flat.Floor, o.Flat.AreaSqFt,
                o.Flat.ApartmentId, o.Flat.Apartment!.Name, o.OwnershipStartDate))
            .ToListAsync(ct);

    public async Task<FlatLedgerDto> GetMyLedgerAsync(string userId, int? flatId, int? month, int? year, CancellationToken ct)
    {
        MonthPeriod period;
        if (month is null && year is null)
            period = MonthPeriod.PreviousOf(clock.Today);
        else
            period = MonthPeriod.From(year, month);

        var myFlats = await GetMyFlatsAsync(userId, ct);
        if (myFlats.Count == 0)
            throw new NotFoundException("No flats are currently assigned to your account.");

        var targetFlatId = flatId ?? myFlats[0].FlatId;
        if (myFlats.All(f => f.FlatId != targetFlatId))
            throw new ForbiddenAccessException("You can only view the ledger of flats you own.");

        return await ledger.GetFlatLedgerAsync(targetFlatId, period.Month, period.Year, ct);
    }
}
