using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

/// <summary>User management is Admin-only, except the flat-owner picker used when assigning owners to flats.</summary>
[Route("api/users")]
public sealed class UsersController(IUserService users) : ApiControllerBase
{
    /// <summary>Active flat-owner accounts (id, name, email) for the owner picker.</summary>
    [HttpGet("owner-options")]
    [Authorize(Policy = Policies.ManageApartments)]
    public Task<IReadOnlyList<OwnerOptionDto>> GetOwnerOptions(CancellationToken ct) => users.GetOwnerOptionsAsync(ct);

    /// <summary>Paged user list. Filter with role=Admin|ApartmentAdmin|FlatOwner, isActive, search; sort with sortBy/sortDir.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<PagedResult<UserDto>> Get([FromQuery] UserQuery query, CancellationToken ct) => users.GetPagedAsync(query, ct);

    [HttpGet("{id}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<UserDto> GetById(string id, CancellationToken ct) => users.GetByIdAsync(id, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken ct)
    {
        var user = await users.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<UserDto> Update(string id, UpdateUserRequest request, CancellationToken ct) => users.UpdateAsync(id, request, ct);

    /// <summary>Deactivates the account and revokes its sessions.</summary>
    [HttpPatch("{id}/deactivate")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<UserDto> Deactivate(string id, CancellationToken ct) => users.SetActiveAsync(id, false, ct);

    [HttpPatch("{id}/activate")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<UserDto> Activate(string id, CancellationToken ct) => users.SetActiveAsync(id, true, ct);

    /// <summary>Sets a new password for the user (admin reset), unlocks the account and revokes its sessions.</summary>
    [HttpPost("{id}/reset-password")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest request, CancellationToken ct)
    {
        await users.ResetPasswordAsync(id, request, ct);
        return NoContent();
    }
}
