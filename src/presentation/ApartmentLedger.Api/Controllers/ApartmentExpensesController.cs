using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.ApartmentExpenses;
using ApartmentLedger.Application.Features.FlatExpenses;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api/apartments/{apartmentId:int}")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class ApartmentExpensesController(IApartmentExpenseService expenses, IFlatExpenseService flatExpenses) : ApiControllerBase
{
    /// <summary>Common expense line items for the month, with the month total.</summary>
    [HttpGet("expenses")]
    public Task<MonthlyApartmentExpensesDto> Get(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        expenses.GetMonthAsync(apartmentId, month, year, ct);

    [HttpPost("expenses")]
    [ProducesResponseType<ApartmentExpenseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ApartmentExpenseDto>> Create(int apartmentId, ApartmentExpenseRequest request, CancellationToken ct)
    {
        var expense = await expenses.CreateAsync(apartmentId, request, ct);
        return StatusCode(StatusCodes.Status201Created, expense);
    }

    /// <summary>Saves the whole monthly grid (create/update/delete line items) in one transaction.</summary>
    [HttpPut("expenses")]
    public Task<MonthlyApartmentExpensesDto> SaveMonth(int apartmentId, SaveMonthlyExpensesRequest request, CancellationToken ct) =>
        expenses.SaveMonthAsync(apartmentId, request, ct);

    [HttpPut("expenses/{id:int}")]
    public Task<ApartmentExpenseDto> Update(int apartmentId, int id, ApartmentExpenseRequest request, CancellationToken ct) =>
        expenses.UpdateAsync(apartmentId, id, request, ct);

    [HttpDelete("expenses/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int apartmentId, int id, CancellationToken ct)
    {
        await expenses.DeleteAsync(apartmentId, id, ct);
        return NoContent();
    }

    /// <summary>All flat-specific charges of the apartment for the month.</summary>
    [HttpGet("flat-expenses")]
    public Task<ApartmentFlatExpensesDto> GetFlatExpenses(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        flatExpenses.GetApartmentMonthAsync(apartmentId, month, year, ct);
}
