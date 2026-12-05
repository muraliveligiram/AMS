using ApartmentLedger.Api.Infrastructure;
using ApartmentLedger.Application.Common.Interfaces;
using ApartmentLedger.Application.Features.Categories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Roles = ApartmentLedger.Domain.Common.Roles;

namespace ApartmentLedger.Api.Controllers;

[Route("api/categories")]
public sealed class CategoriesController(ICategoryService categories, ICurrentUserService currentUser) : ApiControllerBase
{
    /// <summary>All categories (any signed-in user). includeInactive=true is honoured for admins only.</summary>
    [HttpGet]
    [Authorize]
    public Task<IReadOnlyList<CategoryDto>> Get([FromQuery] bool includeInactive, CancellationToken ct) =>
        categories.GetAllAsync(includeInactive && currentUser.IsInRole(Roles.Admin), ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest request, CancellationToken ct)
    {
        var category = await categories.CreateAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, category);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    public Task<CategoryDto> Update(int id, CategoryRequest request, CancellationToken ct) => categories.UpdateAsync(id, request, ct);

    /// <summary>Deletes an unused category. In-use categories return 409 – deactivate them instead.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin, Policy = Policies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await categories.DeleteAsync(id, ct);
        return NoContent();
    }
}
