using Nepenthes.Api.Extensions;
using Nepenthes.Application.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Nepenthes.Api.Controllers;

/// <summary>
/// Reportes por rango de días locales del negocio (<c>from</c>/<c>to</c> en formato yyyy-MM-dd; por defecto, últimos 30 días).
/// </summary>
[Route("api/reports")]
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public sealed class ReportsController(ReportService reports) : ApiControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard([FromQuery] ReportRangeQuery query, CancellationToken cancellationToken) =>
        reports.GetDashboardAsync(query, cancellationToken);

    [HttpGet("sales")]
    public Task<SalesReportDto> Sales([FromQuery] ReportRangeQuery query, CancellationToken cancellationToken) =>
        reports.GetSalesAsync(query, cancellationToken);

    [HttpGet("top-products")]
    public Task<TopProductsReportDto> TopProducts([FromQuery] ReportRangeQuery query, CancellationToken cancellationToken) =>
        reports.GetTopProductsAsync(query, cancellationToken);

    /// <summary>Ganancia bruta (ingresos − costo de lo vendido) y neta (bruta − mermas − ajustes negativos).</summary>
    [HttpGet("profit")]
    public Task<ProfitReportDto> Profit([FromQuery] ReportRangeQuery query, CancellationToken cancellationToken) =>
        reports.GetProfitAsync(query, cancellationToken);

    [HttpGet("inventory-rotation")]
    public Task<InventoryRotationReportDto> InventoryRotation([FromQuery] ReportRangeQuery query, CancellationToken cancellationToken) =>
        reports.GetInventoryRotationAsync(query, cancellationToken);

    [HttpGet("low-stock")]
    public Task<IReadOnlyList<LowStockRow>> LowStock(CancellationToken cancellationToken) => reports.GetLowStockAsync(cancellationToken);

    /// <summary>Exporta un reporte a Excel (xlsx) o PDF.</summary>
    [HttpGet("export")]
    [ProducesResponseType<FileContentResult>(StatusCodes.Status200OK, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "application/pdf")]
    public async Task<FileContentResult> Export([FromQuery] ReportExportQuery query, CancellationToken cancellationToken) =>
        Download(await reports.ExportAsync(query, cancellationToken));
}
