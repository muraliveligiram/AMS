using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Apartments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

/// <summary>Apartment admins can list and read only their assigned apartments; creating, editing and deleting is Admin-only.</summary>
[Route("api/apartments")]
public sealed class ApartmentsController(IApartmentService apartments) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = Policies.ManageApartments)]
    public Task<PagedResult<ApartmentDto>> Get([FromQuery] PagedRequest query, CancellationToken ct) => apartments.GetPagedAsync(query, ct);

    [HttpGet("{apartmentId:int}")]
    [Authorize(Policy = Policies.ManageApartments)]
    public Task<ApartmentDto> GetById(int apartmentId, CancellationToken ct) => apartments.GetByIdAsync(apartmentId, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType<ApartmentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ApartmentDto>> Create(ApartmentRequest request, CancellationToken ct)
    {
        var apartment = await apartments.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { apartmentId = apartment.Id }, apartment);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<ApartmentDto> Update(int id, ApartmentRequest request, CancellationToken ct) => apartments.UpdateAsync(id, request, ct);

    /// <summary>Soft-deletes the apartment and its flats.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await apartments.DeleteAsync(id, ct);
        return NoContent();
    }
}
