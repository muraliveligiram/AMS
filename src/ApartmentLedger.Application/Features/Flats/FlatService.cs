using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Flats;

public interface IFlatService
{
    Task<PagedResult<FlatDto>> GetPagedAsync(int apartmentId, FlatQuery query, CancellationToken ct);
    Task<FlatDto> GetByIdAsync(int id, CancellationToken ct);
    Task<FlatDto> CreateAsync(int apartmentId, FlatRequest request, CancellationToken ct);
    Task<BulkFlatResult> BulkCreateAsync(int apartmentId, BulkFlatRequest request, CancellationToken ct);
    Task<FlatDto> UpdateAsync(int id, FlatRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public sealed class FlatService(
    IApplicationDbContext db,
    IValidator<FlatRequest> validator,
    IValidator<BulkFlatRequest> bulkValidator) : IFlatService
{
    public async Task<PagedResult<FlatDto>> GetPagedAsync(int apartmentId, FlatQuery query, CancellationToken ct)
    {
        await EnsureApartmentExistsAsync(apartmentId, ct);

        var flats = db.Flats.AsNoTracking().Where(f => f.ApartmentId == apartmentId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            flats = flats.Where(f => f.FlatNumber.Contains(s) ||
                                     f.Owners.Any(o => o.OwnershipEndDate == null && !o.IsDeleted && o.OwnerName.Contains(s)));
        }

        flats = query.SortBy?.ToLowerInvariant() switch
        {
            "area" or "areasqft" => flats.OrderByDir(f => f.AreaSqFt, query.Descending),
            "floor" => query.Descending
                ? flats.OrderByDescending(f => f.Floor).ThenByDescending(f => f.FlatNumber)
                : flats.OrderBy(f => f.Floor).ThenBy(f => f.FlatNumber),
            _ => query.Descending
                ? flats.OrderByDescending(f => f.FlatNumber.Length).ThenByDescending(f => f.FlatNumber)
                : flats.OrderBy(f => f.FlatNumber.Length).ThenBy(f => f.FlatNumber)
        };

        return await flats.Select(Projection).ToPagedResultAsync(query, ct);
    }

    public async Task<FlatDto> GetByIdAsync(int id, CancellationToken ct) =>
        await db.Flats.AsNoTracking().Where(f => f.Id == id).Select(Projection).FirstOrDefaultAsync(ct)
        ?? throw NotFoundException.For("Flat", id);

    public async Task<FlatDto> CreateAsync(int apartmentId, FlatRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        await EnsureApartmentExistsAsync(apartmentId, ct);
        var number = request.FlatNumber.Trim();
        await EnsureNumbersFreeAsync(apartmentId, [number], null, ct);

        var flat = new Flat { ApartmentId = apartmentId };
        Apply(flat, request);
        db.Flats.Add(flat);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(flat.Id, ct);
    }

    public async Task<BulkFlatResult> BulkCreateAsync(int apartmentId, BulkFlatRequest request, CancellationToken ct)
    {
        await bulkValidator.EnsureValidAsync(request, ct);
        await EnsureApartmentExistsAsync(apartmentId, ct);

        var prefix = request.Prefix?.Trim() ?? string.Empty;
        var flats = Enumerable.Range(request.From, request.To - request.From + 1)
            .Select(n => new Flat
            {
                ApartmentId = apartmentId,
                FlatNumber = prefix + n,
                Floor = request.Floor ?? n / 100,
                AreaSqFt = request.AreaSqFt,
                IsOccupied = request.IsOccupied,
                ExcludeWhenUnassignedFrom = FirstOfMonth(request.ExcludeWhenUnassignedFrom)
            })
            .ToList();

        await EnsureNumbersFreeAsync(apartmentId, flats.Select(f => f.FlatNumber).ToList(), null, ct);

        db.Flats.AddRange(flats);
        await db.SaveChangesAsync(ct);

        var ids = flats.Select(f => f.Id).ToList();
        var dtos = await db.Flats.AsNoTracking().Where(f => ids.Contains(f.Id))
            .OrderBy(f => f.FlatNumber.Length).ThenBy(f => f.FlatNumber)
            .Select(Projection).ToListAsync(ct);
        return new BulkFlatResult(dtos.Count, dtos);
    }

    public async Task<FlatDto> UpdateAsync(int id, FlatRequest request, CancellationToken ct)
    {
        await validator.EnsureValidAsync(request, ct);
        var flat = await db.Flats.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw NotFoundException.For("Flat", id);
        await EnsureNumbersFreeAsync(flat.ApartmentId, [request.FlatNumber.Trim()], id, ct);

        Apply(flat, request);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(id, ct);
    }

    /// <summary>Soft-deletes the flat and its ownership records. Its past flat expenses are kept for audit.</summary>
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var flat = await db.Flats.FirstOrDefaultAsync(f => f.Id == id, ct) ?? throw NotFoundException.For("Flat", id);
        var owners = await db.FlatOwners.Where(o => o.FlatId == id).ToListAsync(ct);
        db.FlatOwners.RemoveRange(owners);
        db.Flats.Remove(flat);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureApartmentExistsAsync(int apartmentId, CancellationToken ct)
    {
        if (!await db.Apartments.AnyAsync(a => a.Id == apartmentId, ct))
            throw NotFoundException.For("Apartment", apartmentId);
    }

    private async Task EnsureNumbersFreeAsync(int apartmentId, IReadOnlyCollection<string> numbers, int? excludeFlatId, CancellationToken ct)
    {
        var taken = await db.Flats
            .Where(f => f.ApartmentId == apartmentId && numbers.Contains(f.FlatNumber) && f.Id != excludeFlatId)
            .Select(f => f.FlatNumber)
            .ToListAsync(ct);
        if (taken.Count > 0)
            throw new ConflictException($"Flat number(s) already exist in this apartment: {string.Join(", ", taken.Order())}.");
    }

    private static void Apply(Flat f, FlatRequest r)
    {
        f.FlatNumber = r.FlatNumber.Trim();
        f.Floor = r.Floor;
        f.AreaSqFt = r.AreaSqFt;
        f.IsOccupied = r.IsOccupied;
        f.ExcludeWhenUnassignedFrom = FirstOfMonth(r.ExcludeWhenUnassignedFrom);
    }

    private static DateOnly? FirstOfMonth(DateOnly? d) => d is { } v ? new DateOnly(v.Year, v.Month, 1) : null;

    private static readonly System.Linq.Expressions.Expression<Func<Flat, FlatDto>> Projection = f =>
        new FlatDto(
            f.Id, f.ApartmentId, f.FlatNumber, f.Floor, f.AreaSqFt, f.IsOccupied, f.ExcludeWhenUnassignedFrom,
            f.Owners.Where(o => o.OwnershipEndDate == null && !o.IsDeleted).Select(o => (int?)o.Id).FirstOrDefault(),
            f.Owners.Where(o => o.OwnershipEndDate == null && !o.IsDeleted).Select(o => o.OwnerName).FirstOrDefault(),
            f.Owners.Where(o => o.OwnershipEndDate == null && !o.IsDeleted).Select(o => o.UserId).FirstOrDefault());
}
