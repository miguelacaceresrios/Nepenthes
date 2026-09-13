using GymDrinks.Api.Extensions;
using GymDrinks.Application.Sales;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GymDrinks.Api.Controllers;

/// <summary>
/// Disponible para todos los roles. El cajero solo ve y anula sus propias ventas (dentro de la ventana configurada).
/// </summary>
[Route("api/sales")]
public sealed class SalesController(SaleService sales) : ApiControllerBase
{
    [HttpGet]
    public Task<SaleSearchResult> Search([FromQuery] SaleSearchQuery query, CancellationToken cancellationToken) =>
        sales.SearchAsync(query, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<SaleDetailDto> Get(int id, CancellationToken cancellationToken) => sales.GetAsync(id, cancellationToken);

    /// <summary>Registra una venta y descuenta el stock en la misma transacción.</summary>
    [HttpPost]
    [ProducesResponseType<SaleDetailDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<SaleDetailDto>> Register(RegisterSaleRequest request, CancellationToken cancellationToken)
    {
        var sale = await sales.RegisterAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = sale.Id }, sale);
    }

    /// <summary>Anula la venta, devuelve el stock y registra quién y por qué en la auditoría.</summary>
    [HttpPost("{id:int}/void")]
    [EnableRateLimiting(RateLimitPolicies.Sensitive)]
    public Task<SaleDetailDto> Void(int id, VoidSaleRequest request, CancellationToken cancellationToken) =>
        sales.VoidAsync(id, request, cancellationToken);

    /// <summary>Ticket PDF de 80 mm. Con <c>download=true</c> se descarga; si no, se muestra en el navegador para imprimir.</summary>
    [HttpGet("{id:int}/ticket")]
    [Produces("application/pdf")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/pdf")]
    public async Task<FileContentResult> GetTicket(int id, [FromQuery] bool download, CancellationToken cancellationToken)
    {
        var ticket = await sales.GetTicketAsync(id, cancellationToken);
        return download ? Download(ticket) : File(ticket.Content, ticket.ContentType);
    }
}
