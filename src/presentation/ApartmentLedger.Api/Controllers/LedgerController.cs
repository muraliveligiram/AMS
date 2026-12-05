using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Features.Dashboard;
using ApartmentLedger.Application.Features.Ledger;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api")]
[Authorize(Policy = Policies.ManageApartments)]
public sealed class LedgerController(ILedgerService ledger, IDashboardService dashboard, IStatementPdfRenderer pdf, ILedgerPdfRenderer ledgerPdf) : ApiControllerBase
{
    /// <summary>Ledger for every flat of the apartment: common share, flat-specific charges and total due.</summary>
    [HttpGet("apartments/{apartmentId:int}/ledger")]
    public Task<ApartmentLedgerDto> GetApartmentLedger(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        ledger.GetApartmentLedgerAsync(apartmentId, month, year, ct);

    /// <summary>The apartment ledger for the month (every flat, totals and category breakdown) as a PDF download.</summary>
    [HttpGet("apartments/{apartmentId:int}/ledger/pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetApartmentLedgerPdf(int apartmentId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct)
    {
        var report = await ledger.GetApartmentLedgerAsync(apartmentId, month, year, ct);
        return File(ledgerPdf.Render(report), "application/pdf", LedgerReportFileName.For(report));
    }

    /// <summary>One flat's statement exactly as its owner sees it.</summary>
    [HttpGet("flats/{flatId:int}/ledger")]
    public Task<FlatLedgerDto> GetFlatLedger(int flatId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        ledger.GetFlatLedgerAsync(flatId, month, year, ct);

    /// <summary>One flat's monthly statement as a PDF download.</summary>
    [HttpGet("flats/{flatId:int}/ledger/pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFlatLedgerPdf(int flatId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct)
    {
        var statement = await ledger.GetFlatLedgerAsync(flatId, month, year, ct);
        return File(pdf.Render(statement), "application/pdf", StatementFileName.For(statement));
    }

    [HttpGet("dashboard")]
    public Task<AdminDashboardDto> GetDashboard(CancellationToken ct) => dashboard.GetAdminSummaryAsync(ct);
}
