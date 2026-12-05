using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Models;
using ApartmentLedger.Application.Features.Flats;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class FlatsController(IFlatService flats) : ApiControllerBase
{
    [HttpGet("apartments/{apartmentId:int}/flats")]
    public Task<PagedResult<FlatDto>> Get(int apartmentId, [FromQuery] FlatQuery query, CancellationToken ct) =>
        flats.GetPagedAsync(apartmentId, query, ct);

    [HttpPost("apartments/{apartmentId:int}/flats")]
    [ProducesResponseType<FlatDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<FlatDto>> Create(int apartmentId, FlatRequest request, CancellationToken ct)
    {
        var flat = await flats.CreateAsync(apartmentId, request, ct);
        return CreatedAtAction(nameof(GetById), new { flatId = flat.Id }, flat);
    }

    /// <summary>Creates a numeric range of flats, e.g. { "from": 101, "to": 110, "areaSqFt": 1100 }.</summary>
    [HttpPost("apartments/{apartmentId:int}/flats/bulk")]
    [ProducesResponseType<BulkFlatResult>(StatusCodes.Status201Created)]
    public async Task<ActionResult<BulkFlatResult>> BulkCreate(int apartmentId, BulkFlatRequest request, CancellationToken ct)
    {
        var result = await flats.BulkCreateAsync(apartmentId, request, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpGet("flats/{flatId:int}")]
    public Task<FlatDto> GetById(int flatId, CancellationToken ct) => flats.GetByIdAsync(flatId, ct);

    [HttpPut("flats/{flatId:int}")]
    public Task<FlatDto> Update(int flatId, FlatRequest request, CancellationToken ct) => flats.UpdateAsync(flatId, request, ct);

    [HttpDelete("flats/{flatId:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int flatId, CancellationToken ct)
    {
        await flats.DeleteAsync(flatId, ct);
        return NoContent();
    }
}
