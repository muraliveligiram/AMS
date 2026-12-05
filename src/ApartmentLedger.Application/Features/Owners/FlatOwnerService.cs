using ApartmentLedger.Application.Common.Exceptions;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Common.Validation;
using ApartmentLedger.Domain.Common;
using ApartmentLedger.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ApartmentLedger.Application.Features.Owners;

public interface IFlatOwnerService
{
    Task<FlatOwnershipDto> GetAsync(int flatId, CancellationToken ct);
    Task<FlatOwnershipDto> AssignAsync(int flatId, AssignOwnerRequest request, CancellationToken ct);
    Task<FlatOwnershipDto> UpdateCurrentAsync(int flatId, UpdateOwnerRequest request, CancellationToken ct);
    Task<FlatOwnershipDto> EndCurrentAsync(int flatId, EndOwnershipRequest request, CancellationToken ct);
}

public sealed class FlatOwnerService(
    IApplicationDbContext db,
    IValidator<AssignOwnerRequest> assignValidator,
    IValidator<UpdateOwnerRequest> updateValidator) : IFlatOwnerService
{
    public async Task<FlatOwnershipDto> GetAsync(int flatId, CancellationToken ct)
    {
        var flat = await db.Flats.AsNoTracking().FirstOrDefaultAsync(f => f.Id == flatId, ct)
                   ?? throw NotFoundException.For("Flat", flatId);

        var history = await db.FlatOwners.AsNoTracking()
            .Where(o => o.FlatId == flatId)
            .OrderByDescending(o => o.OwnershipEndDate == null)
            .ThenByDescending(o => o.OwnershipStartDate)
            .Select(o => new FlatOwnerDto(
                o.Id, o.FlatId, o.UserId, o.User!.Email ?? string.Empty, o.OwnerName, o.Phone, o.Email,
                o.OwnershipStartDate, o.OwnershipEndDate, o.OwnershipEndDate == null))
            .ToListAsync(ct);

        return new FlatOwnershipDto(flat.Id, flat.FlatNumber, flat.ApartmentId, history.FirstOrDefault(h => h.IsCurrent), history);
    }

    public async Task<FlatOwnershipDto> AssignAsync(int flatId, AssignOwnerRequest request, CancellationToken ct)
    {
        await assignValidator.EnsureValidAsync(request, ct);
        if (!await db.Flats.AnyAsync(f => f.Id == flatId, ct))
            throw NotFoundException.For("Flat", flatId);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, ct)
                   ?? throw NotFoundException.For("User", request.UserId);
        if (!user.IsActive)
            throw new BusinessRuleException("The selected user account is deactivated.");
        if (user.Role != Roles.FlatOwner)
            throw new BusinessRuleException("Only users with the FlatOwner role can be assigned as flat owners.");

        var current = await db.FlatOwners.FirstOrDefaultAsync(o => o.FlatId == flatId && o.OwnershipEndDate == null, ct);
        if (current is not null)
        {
            if (current.UserId == user.Id)
                throw new ConflictException("This user is already the current owner of the flat.");
            if (request.OwnershipStartDate <= current.OwnershipStartDate)
                throw new BusinessRuleException(
                    $"The new ownership must start after the current owner's start date ({current.OwnershipStartDate:yyyy-MM-dd}).");
            current.OwnershipEndDate = request.OwnershipStartDate.AddDays(-1);
        }

        db.FlatOwners.Add(new FlatOwner
        {
            FlatId = flatId,
            UserId = user.Id,
            OwnerName = string.IsNullOrWhiteSpace(request.OwnerName) ? user.FullName : request.OwnerName.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? user.PhoneNumber : request.Phone.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? user.Email : request.Email.Trim(),
            OwnershipStartDate = request.OwnershipStartDate
        });

        await db.SaveChangesAsync(ct);
        return await GetAsync(flatId, ct);
    }

    public async Task<FlatOwnershipDto> UpdateCurrentAsync(int flatId, UpdateOwnerRequest request, CancellationToken ct)
    {
        await updateValidator.EnsureValidAsync(request, ct);
        var current = await db.FlatOwners.FirstOrDefaultAsync(o => o.FlatId == flatId && o.OwnershipEndDate == null, ct)
                      ?? throw new NotFoundException($"Flat '{flatId}' has no current owner.");

        var previousEnd = await db.FlatOwners
            .Where(o => o.FlatId == flatId && o.Id != current.Id && o.OwnershipEndDate != null)
            .MaxAsync(o => o.OwnershipEndDate, ct);
        if (previousEnd is not null && request.OwnershipStartDate <= previousEnd)
            throw new BusinessRuleException($"Start date must be after the previous owner's end date ({previousEnd:yyyy-MM-dd}).");

        current.OwnerName = request.OwnerName.Trim();
        current.Phone = request.Phone?.Trim();
        current.Email = request.Email?.Trim();
        current.OwnershipStartDate = request.OwnershipStartDate;
        await db.SaveChangesAsync(ct);
        return await GetAsync(flatId, ct);
    }

    public async Task<FlatOwnershipDto> EndCurrentAsync(int flatId, EndOwnershipRequest request, CancellationToken ct)
    {
        var current = await db.FlatOwners.FirstOrDefaultAsync(o => o.FlatId == flatId && o.OwnershipEndDate == null, ct)
                      ?? throw new NotFoundException($"Flat '{flatId}' has no current owner.");
        if (request.OwnershipEndDate < current.OwnershipStartDate)
            throw new BusinessRuleException("End date cannot be before the ownership start date.");

        current.OwnershipEndDate = request.OwnershipEndDate;
        await db.SaveChangesAsync(ct);
        return await GetAsync(flatId, ct);
    }
}
