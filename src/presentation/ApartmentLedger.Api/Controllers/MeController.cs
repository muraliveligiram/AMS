using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Ledger;
using ApartmentLedger.Application.Features.Me;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

/// <summary>
/// Flat-owner portal. The user id always comes from the access token, never from the request, and the
/// service verifies ownership of the requested flat – an owner cannot read another flat's data.
/// </summary>
[Route("api/me")]
[Authorize(Roles = Roles.FlatOwner, Policy = Policies.FlatOwnerOnly)]
public sealed class MeController(IOwnerPortalService portal, ICurrentUserService currentUser, IStatementPdfRenderer pdf) : ApiControllerBase
{
    [HttpGet("flats")]
    public Task<IReadOnlyList<MyFlatDto>> GetMyFlats(CancellationToken ct) => portal.GetMyFlatsAsync(currentUser.UserId!, ct);

    /// <summary>Statement for one of my flats. month/year default to the previous month; flatId to my first flat.</summary>
    [HttpGet("ledger")]
    public Task<FlatLedgerDto> GetMyLedger([FromQuery] int? flatId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct) =>
        portal.GetMyLedgerAsync(currentUser.UserId!, flatId, month, year, ct);

    /// <summary>Statement for one of my flats as a PDF download. Same defaults and ownership check as <c>ledger</c>.</summary>
    [HttpGet("ledger/pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyLedgerPdf([FromQuery] int? flatId, [FromQuery] int? month, [FromQuery] int? year, CancellationToken ct)
    {
        var statement = await portal.GetMyLedgerAsync(currentUser.UserId!, flatId, month, year, ct);
        return File(pdf.Render(statement), "application/pdf", StatementFileName.For(statement));
    }
}
