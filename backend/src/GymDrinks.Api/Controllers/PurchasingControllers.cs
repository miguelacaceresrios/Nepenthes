using GymDrinks.Api.Extensions;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Common.Paging;
using GymDrinks.Application.Purchasing.Purchases;
using GymDrinks.Application.Purchasing.Suppliers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymDrinks.Api.Controllers;

[Route("api/suppliers")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class SuppliersController(SupplierService suppliers) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<SupplierDto>> Search([FromQuery] SupplierSearchQuery query, CancellationToken cancellationToken) =>
        suppliers.SearchAsync(query, cancellationToken);

    /// <summary>Proveedores activos para selectores.</summary>
    [HttpGet("options")]
    public Task<IReadOnlyList<SupplierOptionDto>> Options(CancellationToken cancellationToken) =>
        suppliers.ListActiveOptionsAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public Task<SupplierDto> Get(int id, CancellationToken cancellationToken) => suppliers.GetAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType<SupplierDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SupplierDto>> Create(SaveSupplierRequest request, CancellationToken cancellationToken)
    {
        var supplier = await suppliers.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = supplier.Id }, supplier);
    }

    [HttpPut("{id:int}")]
    public Task<SupplierDto> Update(int id, SaveSupplierRequest request, CancellationToken cancellationToken) =>
        suppliers.UpdateAsync(id, request, cancellationToken);

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> SetStatus(int id, SetActiveRequest request, CancellationToken cancellationToken)
    {
        await suppliers.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }
}

[Route("api/purchases")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class PurchasesController(PurchaseService purchases) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<PurchaseSummaryDto>> Search([FromQuery] PurchaseSearchQuery query, CancellationToken cancellationToken) =>
        purchases.SearchAsync(query, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<PurchaseDetailDto> Get(int id, CancellationToken cancellationToken) => purchases.GetAsync(id, cancellationToken);

    /// <summary>Registra una compra recibida: suma stock y recalcula el costo promedio de cada producto.</summary>
    [HttpPost]
    [ProducesResponseType<PurchaseDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PurchaseDetailDto>> Register(RegisterPurchaseRequest request, CancellationToken cancellationToken)
    {
        var purchase = await purchases.RegisterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = purchase.Id }, purchase);
    }

    /// <summary>Anula la compra retirando su stock. Falla si esas unidades ya se vendieron.</summary>
    [HttpPost("{id:int}/void")]
    [EnableRateLimiting(RateLimitPolicies.Sensitive)]
    public Task<PurchaseDetailDto> Void(int id, VoidPurchaseRequest request, CancellationToken cancellationToken) =>
        purchases.VoidAsync(id, request, cancellationToken);
}
