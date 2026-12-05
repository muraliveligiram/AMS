using Microsoft.AspNetCore.Mvc;

namespace ApartmentLedger.Api.Controllers;

[ApiController]
[Produces("application/json")]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
public abstract class ApiControllerBase : ControllerBase;
