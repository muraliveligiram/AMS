using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Security;
using ApartmentLedger.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Dashboard;

public sealed record MonthTotalDto(int Month, int Year, decimal CommonExpenses, decimal FlatSpecificExpenses);

/// <summary>
/// Summary for the management dashboard. For an ApartmentAdmin every figure covers only their apartments:
/// ActiveOwners counts the owners of those flats and ActiveAdmins the apartment admins assigned to them.
/// </summary>
public sealed record AdminDashboardDto(
    int Apartments, int Flats, int FlatsWithoutOwner, int ActiveOwners, int ActiveAdmins, int Categories,
    IReadOnlyList<MonthTotalDto> RecentMonths);

public interface IDashboardService
{
    Task<AdminDashboardDto> GetAdminSummaryAsync(CancellationToken ct);
}

public sealed class DashboardService(IApplicationDbContext db, IDateTimeProvider clock, IApartmentAccess access) : IDashboardService
{
    public async Task<AdminDashboardDto> GetAdminSummaryAsync(CancellationToken ct)
    {
        var scope = await access.GetApartmentIdsAsync(ct);

        var apartmentsQ = db.Apartments.AsQueryable();
        var flatsQ = db.Flats.Where(f => !f.Apartment!.IsDeleted);
        var commonQ = db.ApartmentExpenses.AsQueryable();
        var specificQ = db.FlatExpenses.AsQueryable();
        if (scope is not null)
        {
            apartmentsQ = apartmentsQ.Where(a => scope.Contains(a.Id));
            flatsQ = flatsQ.Where(f => scope.Contains(f.ApartmentId));
            commonQ = commonQ.Where(e => scope.Contains(e.ApartmentId));
            specificQ = specificQ.Where(e => scope.Contains(e.Flat!.ApartmentId));
        }

        var apartments = await apartmentsQ.CountAsync(ct);
        var flats = await flatsQ.CountAsync(ct);
        var withoutOwner = await flatsQ.CountAsync(f => !f.Owners.Any(o => o.OwnershipEndDate == null && !o.IsDeleted), ct);
        var categories = await db.ExpenseCategories.CountAsync(c => c.IsActive, ct);

        int owners, admins;
        if (scope is null)
        {
            owners = await db.Users.CountAsync(u => u.IsActive && u.Role == Roles.FlatOwner, ct);
            admins = await db.Users.CountAsync(u => u.IsActive && u.Role == Roles.Admin, ct);
        }
        else
        {
            owners = await db.FlatOwners
                .Where(o => o.OwnershipEndDate == null && scope.Contains(o.Flat!.ApartmentId) && !o.Flat.IsDeleted && o.User!.IsActive)
                .Select(o => o.UserId).Distinct().CountAsync(ct);
            admins = await db.ApartmentAdminAssignments
                .Where(a => scope.Contains(a.ApartmentId) && a.User!.IsActive && a.User.Role == Roles.ApartmentAdmin)
                .Select(a => a.UserId).Distinct().CountAsync(ct);
        }

        // Current month and the five before it.
        var today = clock.Today;
        var periods = Enumerable.Range(0, 6).Select(i => today.AddMonths(-i)).Select(d => new MonthPeriod(d.Year, d.Month)).ToList();
        var from = periods[^1];
        var fromKey = from.Year * 100 + from.Month;

        var common = await commonQ
            .Where(e => e.Year * 100 + e.Month >= fromKey)
            .GroupBy(e => new { e.Year, e.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(e => e.Amount) })
            .ToListAsync(ct);
        var specific = await specificQ
            .Where(e => e.Year * 100 + e.Month >= fromKey)
            .GroupBy(e => new { e.Year, e.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(e => e.Amount) })
            .ToListAsync(ct);

        var recent = periods.Select(p => new MonthTotalDto(p.Month, p.Year,
            common.FirstOrDefault(c => c.Year == p.Year && c.Month == p.Month)?.Total ?? 0,
            specific.FirstOrDefault(c => c.Year == p.Year && c.Month == p.Month)?.Total ?? 0)).ToList();

        return new AdminDashboardDto(apartments, flats, withoutOwner, owners, admins, categories, recent);
    }
}
