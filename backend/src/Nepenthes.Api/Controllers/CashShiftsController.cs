using Nepenthes.Api.Extensions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Sales.CashShifts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Nepenthes.Api.Controllers;

/// <summary>Turnos de caja. El cajero solo ve y cierra los suyos; el administrador, todos.</summary>
[Route("api/cash-shifts")]
public sealed class CashShiftsController(CashShiftService shifts) : ApiControllerBase
{
    [HttpGet]
    public Task<PagedResult<CashShiftDto>> Search([FromQuery] CashShiftSearchQuery query, CancellationToken cancellationToken) =>
        shifts.SearchAsync(query, cancellationToken);

    /// <summary>Turno abierto de quien consulta. Responde 204 si no tiene.</summary>
    [HttpGet("current")]
    [ProducesResponseType<CashShiftDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> GetCurrent(CancellationToken cancellationToken) =>
        await shifts.GetCurrentAsync(cancellationToken) is { } shift ? Ok(shift) : NoContent();

    [HttpGet("{id:int}")]
    public Task<CashShiftDetailDto> Get(int id, CancellationToken cancellationToken) => shifts.GetAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType<CashShiftDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CashShiftDto>> Open(OpenCashShiftRequest request, CancellationToken cancellationToken)
    {
        var shift = await shifts.OpenAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = shift.Id }, shift);
    }

    /// <summary>Registra efectivo que entra o sale sin ser una venta, en el turno abierto de quien lo hace.</summary>
    [HttpPost("current/movements")]
    public Task<CashShiftDetailDto> AddMovement(CashMovementRequest request, CancellationToken cancellationToken) =>
        shifts.AddMovementAsync(request, cancellationToken);

    /// <summary>Cierra el turno con el efectivo contado y devuelve la diferencia.</summary>
    [HttpPost("{id:int}/close")]
    [EnableRateLimiting(RateLimitPolicies.Sensitive)]
    public Task<CashShiftDetailDto> Close(int id, CloseCashShiftRequest request, CancellationToken cancellationToken) =>
        shifts.CloseAsync(id, request, cancellationToken);
}
