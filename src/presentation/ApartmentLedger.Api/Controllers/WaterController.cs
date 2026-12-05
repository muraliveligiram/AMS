using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.Water;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApartmentLedger.Api.Controllers;

[Route("api/apartments/{apartmentId:int}/water")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class WaterController(IWaterService water) : ApiControllerBase
{
    /// <summary>The month's water tankers and every flat's meter readings, with each flat's water charge.</summary>
    [HttpGet]
    public Task<MonthlyWaterDto> Get(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        water.GetMonthAsync(apartmentId, month, year, ct);

    /// <summary>Saves the month's tankers (create/update/delete) and meter readings in one transaction.</summary>
    [HttpPut]
    public Task<MonthlyWaterDto> SaveMonth(int apartmentId, SaveMonthlyWaterRequest request, CancellationToken ct) =>
        water.SaveMonthAsync(apartmentId, request, ct);
}
