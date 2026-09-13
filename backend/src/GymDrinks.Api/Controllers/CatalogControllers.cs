using GymDrinks.Api.Extensions;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Inventory.Catalogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymDrinks.Api.Controllers;

[Route("api/categories")]
public sealed class CategoriesController(CategoryService categories) : ApiControllerBase
{
    /// <summary>Lista de categorías. Disponible para todos los roles (pestañas del punto de venta).</summary>
    [HttpGet]
    public Task<IReadOnlyList<CategoryDto>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        categories.ListAsync(includeInactive, cancellationToken);

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<CategoryDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CategoryDto>> Create(SaveCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await categories.CreateAsync(request, cancellationToken);
        return Created($"/api/categories/{category.Id}", category);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public Task<CategoryDto> Update(int id, SaveCategoryRequest request, CancellationToken cancellationToken) =>
        categories.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await categories.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }
}

[Route("api/brands")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class BrandsController(BrandService brands) : ApiControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<BrandDto>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        brands.ListAsync(includeInactive, cancellationToken);

    [HttpPost]
    [ProducesResponseType<BrandDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<BrandDto>> Create(SaveBrandRequest request, CancellationToken cancellationToken)
    {
        var brand = await brands.CreateAsync(request, cancellationToken);
        return Created($"/api/brands/{brand.Id}", brand);
    }

    [HttpPut("{id:int}")]
    public Task<BrandDto> Update(int id, SaveBrandRequest request, CancellationToken cancellationToken) =>
        brands.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await brands.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }
}

[Route("api/units-of-measure")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class UnitsOfMeasureController(UnitOfMeasureService units) : ApiControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<UnitOfMeasureDto>> List([FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        units.ListAsync(includeInactive, cancellationToken);

    [HttpPost]
    [ProducesResponseType<UnitOfMeasureDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UnitOfMeasureDto>> Create(SaveUnitOfMeasureRequest request, CancellationToken cancellationToken)
    {
        var unit = await units.CreateAsync(request, cancellationToken);
        return Created($"/api/units-of-measure/{unit.Id}", unit);
    }

    [HttpPut("{id:int}")]
    public Task<UnitOfMeasureDto> Update(int id, SaveUnitOfMeasureRequest request, CancellationToken cancellationToken) =>
        units.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await units.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }
}
