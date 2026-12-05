using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Security;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Apartments;

public interface IApartmentService
{
    Task<PagedResult<ApartmentDto>> GetPagedAsync(PagedRequest request, CancellationToken ct);
    Task<ApartmentDto> GetByIdAsync(int id, CancellationToken ct);
    Task<ApartmentDto> CreateAsync(ApartmentRequest request, CancellationToken ct);
    Task<ApartmentDto> UpdateAsync(int id, ApartmentRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public sealed class ApartmentService(IApplicationDbContext db, IValidator<ApartmentRequest> validator, IApartmentAccess access) : IApartmentService
{
    /// <summary>Lists the apartments the caller may manage (all of them for an Admin).</summary>
    public async Task<PagedResult<ApartmentDto>> GetPagedAsync(PagedRequest request, CancellationToken ct)
    {
        var query = db.Apartments.AsNoTracking();
        if (await access.GetApartmentIdsAsync(ct) is { } allowed)
            query = query.Where(a => allowed.Contains(a.Id));
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var s = request.Search.Trim();
            query = query.Where(a => a.Name.Contains(s) || a.City.Contains(s) || a.Address.Contains(s));
        }

        query = request.SortBy?.ToLowerInvariant() switch
        {
            "city" => query.OrderByDir(a => a.City, request.Descending),
            "totalflats" => query.OrderByDir(a => a.TotalFlats, request.Descending),
            "createdat" => query.OrderByDir(a => a.CreatedAt, request.Descending),
            _ => query.OrderByDir(a => a.Name, request.Descending)
        };

        return await query.Select(Projection).ToPagedResultAsync(request, ct);
    }

    public async Task<ApartmentDto> GetByIdAsync(int id, CancellationToken ct) =>
        await db.Apartments.AsNoTracking().Where(a => a.Id == id).Select(Projection).FirstOrDefaultAsync(ct)
        ?? throw NotFoundException.For("Apartment", id);

    public async Task<ApartmentDto> CreateAsync(ApartmentRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        await EnsureUniqueNameAsync(request.Name, null, ct);

        var apartment = new Apartment();
        Apply(apartment, request);
        db.Apartments.Add(apartment);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(apartment.Id, ct);
    }

    public async Task<ApartmentDto> UpdateAsync(int id, ApartmentRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var apartment = await db.Apartments.FirstOrDefaultAsync(a => a.Id == id, ct)
                        ?? throw NotFoundException.For("Apartment", id);
        await EnsureUniqueNameAsync(request.Name, id, ct);

        Apply(apartment, request);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    /// <summary>Soft-deletes the apartment together with its flats and their ownership records.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var apartment = await db.Apartments.FirstOrDefaultAsync(a => a.Id == id, ct)
                        ?? throw NotFoundException.For("Apartment", id);
        var flats = await db.Flats.Where(f => f.ApartmentId == id).ToListAsync(ct);
        var flatIds = flats.Select(f => f.Id).ToList();
        var owners = await db.FlatOwners.Where(o => flatIds.Contains(o.FlatId)).ToListAsync(ct);

        db.FlatOwners.RemoveRange(owners);
        db.Flats.RemoveRange(flats);
        db.Apartments.Remove(apartment);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureUniqueNameAsync(string name, int? excludeId, CancellationToken ct)
    {
        var trimmed = name.Trim();
        if (await db.Apartments.AnyAsync(a => a.Name == trimmed && a.Id != excludeId, ct))
            throw new ConflictException($"An apartment named '{trimmed}' already exists.");
    }

    private static void Apply(Apartment a, ApartmentRequest r)
    {
        a.Name = r.Name.Trim();
        a.Address = r.Address.Trim();
        a.City = r.City.Trim();
        a.TotalFlats = r.TotalFlats;
        a.SplitMethod = r.SplitMethod;
    }

    private static readonly System.Linq.Expressions.Expression<Func<Apartment, ApartmentDto>> Projection = a =>
        new ApartmentDto(a.Id, a.Name, a.Address, a.City, a.TotalFlats, a.SplitMethod,
            a.Flats.Count(f => !f.IsDeleted), a.CreatedAt);
}
