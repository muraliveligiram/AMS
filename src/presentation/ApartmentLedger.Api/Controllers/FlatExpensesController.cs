using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.FlatExpenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api/flats/{flatId:int}/expenses")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class FlatExpensesController(IFlatExpenseService expenses) : ApiControllerBase
{
    [HttpGet]
    public Task<MonthlyFlatExpensesDto> Get(int flatId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        expenses.GetMonthAsync(flatId, month, year, ct);

    [HttpPost]
    [ProducesResponseType<FlatExpenseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<FlatExpenseDto>> Create(int flatId, FlatExpenseRequest request, CancellationToken ct)
    {
        var expense = await expenses.CreateAsync(flatId, request, ct);
        return StatusCode(StatusCodes.Status201Created, expense);
    }

    [HttpPut("{id:int}")]
    public Task<FlatExpenseDto> Update(int flatId, int id, FlatExpenseRequest request, CancellationToken ct) =>
        expenses.UpdateAsync(flatId, id, request, ct);

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int flatId, int id, CancellationToken ct)
    {
        await expenses.DeleteAsync(flatId, id, ct);
        return NoContent();
    }
}
