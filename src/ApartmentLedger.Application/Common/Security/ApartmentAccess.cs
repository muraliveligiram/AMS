using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Common.Security;

/// <summary>
/// Which apartments the caller may manage. Admins may manage every apartment; ApartmentAdmins only those
/// assigned to them; anyone else none. Assignments are read from the database on each request, so changes
/// apply immediately without a new token.
/// </summary>
public interface IApartmentAccess
{
    /// <summary>Null when the caller may access every apartment, otherwise the ids they may access.</summary>
    Task<IReadOnlyCollection<int>?> GetApartmentIdsAsync(CancellationToken ct);

    /// <summary>Throws <see cref="ForbiddenAccessException"/> unless the caller may manage the apartment.</summary>
    Task EnsureApartmentAsync(int apartmentId, CancellationToken ct);

    /// <summary>Throws <see cref="ForbiddenAccessException"/> unless the caller may manage the flat's apartment.
    /// A flat that does not exist passes, so the endpoint returns its usual 404.</summary>
    Task EnsureFlatAsync(int flatId, CancellationToken ct);
}

public sealed class ApartmentAccess(IApplicationDbContext db, ICurrentUserService currentUser) : IApartmentAccess
{
    private const string Denied = "You do not have access to this apartment.";
    private IReadOnlyCollection<int>? _ids;
    private bool _loaded;

    public async Task<IReadOnlyCollection<int>?> GetApartmentIdsAsync(CancellationToken ct)
    {
        if (_loaded) return _ids;

        if (currentUser.IsInRole(Roles.Admin))
            _ids = null;
        else if (currentUser.IsInRole(Roles.ApartmentAdmin) && currentUser.UserId is { } userId)
            _ids = await db.ApartmentAdminAssignments.AsNoTracking()
                .Where(a => a.UserId == userId)
                .Select(a => a.ApartmentId)
                .ToListAsync(ct);
        else
            _ids = [];

        _loaded = true;
        return _ids;
    }

    public async Task EnsureApartmentAsync(int apartmentId, CancellationToken ct)
    {
        var ids = await GetApartmentIdsAsync(ct);
        if (ids is not null && !ids.Contains(apartmentId))
            throw new ForbiddenAccessException(Denied);
    }

    public async Task EnsureFlatAsync(int flatId, CancellationToken ct)
    {
        var ids = await GetApartmentIdsAsync(ct);
        if (ids is null) return;

        var apartmentId = await db.Flats.AsNoTracking().IgnoreQueryFilters()
            .Where(f => f.Id == flatId)
            .Select(f => (int?)f.ApartmentId)
            .FirstOrDefaultAsync(ct);
        if (apartmentId is { } id && !ids.Contains(id))
            throw new ForbiddenAccessException(Denied);
    }
}
