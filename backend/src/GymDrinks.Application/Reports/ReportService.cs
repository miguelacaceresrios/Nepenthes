using GymDrinks.Application.Common.Abstractions;
using GymDrinks.Application.Common.Contracts;
using GymDrinks.Application.Common.Time;
using GymDrinks.Application.Reports.Calculations;
using GymDrinks.Application.Reports.Export;
using GymDrinks.Domain.Inventory;
using GymDrinks.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace GymDrinks.Application.Reports;

/// <summary>
/// Los reportes cargan filas de detalle del periodo y agregan en memoria con los calculadores puros:
/// así la agrupación por día local del gimnasio es exacta y la lógica queda cubierta por tests unitarios.
/// </summary>
public sealed class ReportService(
    IAppDbContext db,
    BusinessCalendar calendar,
    IReportExporter reportExporter,
    TimeProvider timeProvider)
{
    private const int DashboardTopProducts = 5;

    public async Task<DashboardDto> GetDashboardAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var previousPeriod = period.Previous();

        var lines = await LoadSaleLinesAsync(period.Range, cancellationToken);
        var losses = await LoadStockLossesAsync(period.Range, cancellationToken);
        var previousLines = await LoadSaleLinesAsync(previousPeriod.Range, cancellationToken);
        var previousLosses = await LoadStockLossesAsync(previousPeriod.Range, cancellationToken);

        var lowStockCount = await db.Products.CountAsync(
            product => product.IsActive && product.CurrentStock <= product.MinimumStock,
            cancellationToken);
        var openAlertCount = await db.StockAlerts.CountAsync(alert => alert.ResolvedAt == null, cancellationToken);

        return new DashboardDto(
            period.ToDto(),
            ProfitCalculator.Calculate(lines, losses),
            ProfitCalculator.Calculate(previousLines, previousLosses),
            SalesCalculators.BuildTimeSeries(lines, period.From, period.To, query.Granularity, period.TimeZone),
            SalesCalculators.TopProducts(lines, DashboardTopProducts),
            SalesCalculators.ByPaymentMethod(lines),
            lowStockCount,
            openAlertCount);
    }

    public async Task<SalesReportDto> GetSalesAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var lines = await LoadSaleLinesAsync(period.Range, cancellationToken);

        return new SalesReportDto(
            period.ToDto(),
            query.Granularity,
            ProfitCalculator.Calculate(lines, []),
            SalesCalculators.BuildTimeSeries(lines, period.From, period.To, query.Granularity, period.TimeZone),
            SalesCalculators.ByPaymentMethod(lines));
    }

    public async Task<TopProductsReportDto> GetTopProductsAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var lines = await LoadSaleLinesAsync(period.Range, cancellationToken);

        return new TopProductsReportDto(period.ToDto(), SalesCalculators.TopProducts(lines, query.Top));
    }

    public async Task<ProfitReportDto> GetProfitAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var lines = await LoadSaleLinesAsync(period.Range, cancellationToken);
        var losses = await LoadStockLossesAsync(period.Range, cancellationToken);

        var lossRows = losses
            .Select(loss => new StockLossRow(
                loss.OccurredAtUtc,
                loss.ProductId,
                loss.ProductName,
                loss.Type,
                loss.Quantity,
                loss.UnitCost,
                ProfitCalculator.Round(loss.UnitCost * loss.Quantity),
                loss.Reason))
            .ToList();

        return new ProfitReportDto(
            period.ToDto(),
            ProfitCalculator.Calculate(lines, losses),
            ProfitCalculator.ByCategory(lines),
            lossRows);
    }

    public async Task<InventoryRotationReportDto> GetInventoryRotationAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var lines = await LoadSaleLinesAsync(period.Range, cancellationToken);
        var snapshots = await LoadStockSnapshotsAsync(period.Range, cancellationToken);

        var currentInventoryValue = snapshots
            .Where(snapshot => snapshot.IsActive)
            .Sum(snapshot => snapshot.CurrentStock * snapshot.CostPrice);

        return new InventoryRotationReportDto(
            period.ToDto(),
            ProfitCalculator.Round(currentInventoryValue),
            InventoryRotationCalculator.Calculate(snapshots, lines, period.Days));
    }

    public async Task<IReadOnlyList<LowStockRow>> GetLowStockAsync(CancellationToken cancellationToken)
    {
        var products = await db.Products
            .AsNoTracking()
            .Where(product => product.IsActive && product.CurrentStock <= product.MinimumStock)
            .OrderBy(product => product.CurrentStock - product.MinimumStock)
            .ThenBy(product => product.Name)
            .Select(product => new
            {
                product.Id,
                product.Sku,
                product.Name,
                CategoryName = product.Category.Name,
                BrandName = product.Brand.Name,
                product.CurrentStock,
                product.MinimumStock,
                AlertSince = db.StockAlerts
                    .Where(alert => alert.ProductId == product.Id && alert.ResolvedAt == null)
                    .Select(alert => (DateTime?)alert.TriggeredAt)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return products
            .Select(product => new LowStockRow(
                product.Id,
                product.Sku,
                product.Name,
                product.CategoryName,
                product.BrandName,
                product.CurrentStock,
                product.MinimumStock,
                SuggestedOrderQuantity(product.CurrentStock, product.MinimumStock),
                product.AlertSince))
            .ToList();
    }

    public async Task<GeneratedFile> ExportAsync(ReportExportQuery query, CancellationToken cancellationToken)
    {
        var settings = await calendar.GetSettingsAsync(cancellationToken);
        var period = await ResolvePeriodAsync(query, cancellationToken);
        var builder = new ReportDocumentBuilder(settings, timeProvider.GetUtcDateTime());

        var document = query.Report switch
        {
            ReportKind.Sales => builder.Sales(await GetSalesAsync(query, cancellationToken)),
            ReportKind.TopProducts => builder.TopProducts(await GetTopProductsAsync(query, cancellationToken)),
            ReportKind.Profit => builder.Profit(await GetProfitAsync(query, cancellationToken)),
            ReportKind.InventoryRotation => builder.InventoryRotation(await GetInventoryRotationAsync(query, cancellationToken)),
            ReportKind.LowStock => builder.LowStock(await GetLowStockAsync(cancellationToken), period.ToDto()),
            _ => throw new ArgumentOutOfRangeException(nameof(query), query.Report, "Reporte no soportado."),
        };

        return reportExporter.Export(document, query.Format);
    }

    /// <summary>Sugerencia simple de reposición: llevar el stock al doble del mínimo.</summary>
    internal static int SuggestedOrderQuantity(int currentStock, int minimumStock) =>
        Math.Max(Math.Max(minimumStock * 2, minimumStock + 1) - currentStock, 0);

    private async Task<ResolvedPeriod> ResolvePeriodAsync(ReportRangeQuery query, CancellationToken cancellationToken)
    {
        var timeZone = await calendar.GetTimeZoneAsync(cancellationToken);
        var today = BusinessCalendar.ToLocalDate(timeProvider.GetUtcDateTime(), timeZone);
        var to = query.To ?? today;
        var from = query.From ?? to.AddDays(-29);

        return new ResolvedPeriod(from, to, timeZone);
    }

    private async Task<List<SaleLineRecord>> LoadSaleLinesAsync(UtcRange range, CancellationToken cancellationToken) =>
        await db.SaleItems
            .AsNoTracking()
            .Where(item => item.Sale.Status == SaleStatus.Completed
                && item.Sale.SoldAt >= range.FromUtc
                && item.Sale.SoldAt < range.ToUtcExclusive)
            .Select(item => new SaleLineRecord(
                item.SaleId,
                item.Sale.SoldAt,
                item.ProductId,
                item.ProductName,
                item.Product.Category.Name,
                item.Quantity,
                item.UnitPrice,
                item.UnitCost,
                item.Sale.PaymentMethod))
            .ToListAsync(cancellationToken);

    private async Task<List<StockLossRecord>> LoadStockLossesAsync(UtcRange range, CancellationToken cancellationToken) =>
        await db.InventoryMovements
            .AsNoTracking()
            .Where(movement => (movement.Type == MovementType.Waste || movement.Type == MovementType.AdjustmentOut)
                && movement.OccurredAt >= range.FromUtc
                && movement.OccurredAt < range.ToUtcExclusive)
            .OrderBy(movement => movement.OccurredAt)
            .Select(movement => new StockLossRecord(
                movement.ProductId,
                movement.Product.Name,
                movement.OccurredAt,
                movement.Type,
                -movement.Quantity,
                movement.UnitCost,
                movement.Reason))
            .ToListAsync(cancellationToken);

    private async Task<List<ProductStockSnapshot>> LoadStockSnapshotsAsync(UtcRange range, CancellationToken cancellationToken)
    {
        var products = await db.Products
            .AsNoTracking()
            .Select(product => new
            {
                product.Id,
                product.Sku,
                product.Name,
                CategoryName = product.Category.Name,
                product.CostPrice,
                product.CurrentStock,
                product.MinimumStock,
                product.IsActive,
            })
            .ToListAsync(cancellationToken);

        var openingStock = await LoadStockAtAsync(range.FromUtc, cancellationToken);
        var closingStock = await LoadStockAtAsync(range.ToUtcExclusive, cancellationToken);

        return products
            .Select(product => new ProductStockSnapshot(
                product.Id,
                product.Sku,
                product.Name,
                product.CategoryName,
                product.CostPrice,
                openingStock.GetValueOrDefault(product.Id),
                closingStock.GetValueOrDefault(product.Id),
                product.CurrentStock,
                product.MinimumStock,
                product.IsActive))
            .ToList();
    }

    /// <summary>Stock de cada producto justo antes del instante dado, según su último movimiento anterior.</summary>
    private async Task<Dictionary<int, int>> LoadStockAtAsync(DateTime instantUtc, CancellationToken cancellationToken)
    {
        var lastMovementIds = db.InventoryMovements
            .Where(movement => movement.OccurredAt < instantUtc)
            .GroupBy(movement => movement.ProductId)
            .Select(group => group.Max(movement => movement.Id));

        return await db.InventoryMovements
            .AsNoTracking()
            .Where(movement => lastMovementIds.Contains(movement.Id))
            .ToDictionaryAsync(movement => movement.ProductId, movement => movement.StockAfter, cancellationToken);
    }

    private sealed record ResolvedPeriod(DateOnly From, DateOnly To, TimeZoneInfo TimeZone)
    {
        public int Days => To.DayNumber - From.DayNumber + 1;

        public UtcRange Range => BusinessCalendar.ToUtcRange(From, To, TimeZone);

        public ResolvedPeriod Previous() => new(From.AddDays(-Days), From.AddDays(-1), TimeZone);

        public ReportPeriodDto ToDto() => new(From, To, Days);
    }
}
