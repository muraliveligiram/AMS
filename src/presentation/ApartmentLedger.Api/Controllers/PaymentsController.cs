using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class PaymentsController(IPaymentService payments, IPaymentsPdfRenderer pdf) : ApiControllerBase
{
    /// <summary>Every flat's due, amount paid, balance and extra for the month, plus the spare-fund balance.</summary>
    [HttpGet("apartments/{apartmentId:int}/payments")]
    public Task<MonthlyPaymentsDto> GetMonth(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        payments.GetMonthAsync(apartmentId, month, year, ct);

    /// <summary>The month's collections report (every flat, totals and each payment) as a PDF download.</summary>
    [HttpGet("apartments/{apartmentId:int}/payments/pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMonthPdf(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct)
    {
        var report = await payments.GetMonthAsync(apartmentId, month, year, ct);
        return File(pdf.Render(report), "application/pdf", PaymentsReportFileName.For(report));
    }

    /// <summary>The apartment spare fund: all overpayments (paid above the month's due).</summary>
    [HttpGet("apartments/{apartmentId:int}/spare-fund")]
    public Task<SpareFundDto> GetSpareFund(int apartmentId, CancellationToken ct) => payments.GetSpareFundAsync(apartmentId, ct);

    /// <summary>Records a payment from the flat for the month in the body.</summary>
    [HttpPost("flats/{flatId:int}/payments")]
    [ProducesResponseType<PaymentDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PaymentDto>> Create(int flatId, PaymentRequest request, CancellationToken ct)
    {
        var payment = await payments.CreateAsync(flatId, request, ct);
        return StatusCode(StatusCodes.Status201Created, payment);
    }

    [HttpPut("flats/{flatId:int}/payments/{id:int}")]
    public Task<PaymentDto> Update(int flatId, int id, PaymentRequest request, CancellationToken ct) =>
        payments.UpdateAsync(flatId, id, request, ct);

    [HttpDelete("flats/{flatId:int}/payments/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int flatId, int id, CancellationToken ct)
    {
        await payments.DeleteAsync(flatId, id, ct);
        return NoContent();
    }
}
