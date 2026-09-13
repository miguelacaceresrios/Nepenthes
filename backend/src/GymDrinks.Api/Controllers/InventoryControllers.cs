using GymDrinks.Api.Extensions;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Application.Inventory.Alerts;
using GymDrinks.Application.Inventory.Movements;
using GymDrinks.Application.Inventory.Products;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymDrinks.Api.Controllers;

[Route("api/products")]
public sealed class ProductsController(ProductService products) : ApiControllerBase
{
    /// <summary>Catálogo activo para el punto de venta y la consulta de stock (sin costos). Todos los roles.</summary>
    [HttpGet("pos")]
    public Task<IReadOnlyList<PosProductDto>> GetPosCatalog(CancellationToken cancellationToken) =>
        products.GetPosCatalogAsync(cancellationToken);

    [HttpGet]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public Task<PagedResult<ProductDto>> Search([FromQuery] ProductSearchQuery query, CancellationToken cancellationToken) =>
        products.SearchAsync(query, cancellationToken);

    [HttpGet("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public Task<ProductDto> Get(int id, CancellationToken cancellationToken) => products.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductDto>> Create(CreateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await products.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = product.Id }, product);
    }

    /// <summary>Actualiza datos y precios. Los cambios de precio quedan en la auditoría.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    public Task<ProductDto> Update(int id, UpdateProductRequest request, CancellationToken cancellationToken) =>
        products.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [Authorize(Policy = AuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await products.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }
}

[Route("api/inventory")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class InventoryController(InventoryMovementService movements) : ApiControllerBase
{
    [HttpGet("movements")]
    public Task<PagedResult<InventoryMovementDto>> SearchMovements([FromQuery] MovementSearchQuery query, CancellationToken cancellationToken) =>
        movements.SearchAsync(query, cancellationToken);

    /// <summary>Entrada o salida manual, merma o conteo físico. Queda registrado en la auditoría.</summary>
    [HttpPost("adjustments")]
    [EnableRateLimiting(RateLimitPolicies.Sensitive)]
    public Task<StockAdjustmentResultDto> Adjust(StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        movements.AdjustAsync(request, cancellationToken);
}

[Route("api/stock-alerts")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class StockAlertsController(StockAlertService alerts) : ApiControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<StockAlertDto>> GetOpen(CancellationToken cancellationToken) => alerts.GetOpenAsync(cancellationToken);

    [HttpGet("count")]
    public Task<StockAlertCountDto> Count(CancellationToken cancellationToken) => alerts.CountOpenAsync(cancellationToken);

    [HttpPost("{id:int}/acknowledge")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Acknowledge(int id, CancellationToken cancellationToken)
    {
        await alerts.AcknowledgeAsync(id, cancellationToken);
        return NoContent();
    }
}
