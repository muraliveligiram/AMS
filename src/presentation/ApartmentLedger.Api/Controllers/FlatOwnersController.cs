using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.Owners;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api/flats/{flatId:int}/owner")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class FlatOwnersController(IFlatOwnerService owners) : ApiControllerBase
{
    /// <summary>Current owner plus full ownership history.</summary>
    [HttpGet]
    public Task<FlatOwnershipDto> Get(int flatId, CancellationToken ct) => owners.GetAsync(flatId, ct);

    /// <summary>Assigns a new owner; an existing current owner's ownership is closed the day before.</summary>
    [HttpPost]
    public Task<FlatOwnershipDto> Assign(int flatId, AssignOwnerRequest request, CancellationToken ct) =>
        owners.AssignAsync(flatId, request, ct);

    /// <summary>Corrects the current owner's name/contact/start date.</summary>
    [HttpPut]
    public Task<FlatOwnershipDto> Update(int flatId, UpdateOwnerRequest request, CancellationToken ct) =>
        owners.UpdateCurrentAsync(flatId, request, ct);

    /// <summary>Ends the current ownership (flat becomes unassigned), keeping it in history.</summary>
    [HttpPost("end")]
    public Task<FlatOwnershipDto> End(int flatId, EndOwnershipRequest request, CancellationToken ct) =>
        owners.EndCurrentAsync(flatId, request, ct);
}
