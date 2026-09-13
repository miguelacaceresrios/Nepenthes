using System.Globalization;
using GymDrinks.Application.Common.Formatting;
using GymDrinks.Application.Common.Time;
using GymDrinks.Application.Reports.Calculations;

namespace GymDrinks.Application.Reports.Export;

/// <summary>Traduce cada reporte a un <see cref="ReportDocument"/> con títulos y columnas en español.</summary>
internal sealed class ReportDocumentBuilder(BusinessSettingsSnapshot settings, DateTime generatedAtUtc)
{
    private static readonly CultureInfo DateCulture = CultureInfo.GetCultureInfo("es-CO");

    public ReportDocument Sales(SalesReportDto report) => new(
        "Reporte de ventas",
        Subtitle(report.Period),
        FileName("ventas", report.Period),
        settings.CurrencyCode,
        [
            Money("Ingresos", report.Summary.Revenue),
            Money("Costo de lo vendido", report.Summary.CostOfGoodsSold),
            Money("Ganancia bruta", report.Summary.GrossProfit),
            Percent("Margen bruto", report.Summary.GrossMarginPercent),
            Integer("Ventas", report.Summary.SalesCount),
            Integer("Unidades vendidas", report.Summary.UnitsSold),
            Money("Ticket promedio", report.Summary.AverageTicket),
        ],
        [
            new ReportTable(
                "Ventas por periodo",
                [
                    new ReportColumn(GranularityHeader(report.Granularity), ReportColumnFormat.Date),
                    new ReportColumn("Ventas", ReportColumnFormat.Integer),
                    new ReportColumn("Unidades", ReportColumnFormat.Integer),
                    new ReportColumn("Ingresos", ReportColumnFormat.Money),
                    new ReportColumn("Ganancia bruta", ReportColumnFormat.Money),
                ],
                report.Series
                    .Select(point => new object?[] { point.PeriodStart, point.SalesCount, point.UnitsSold, point.Revenue, point.GrossProfit })
                    .ToList()),
            PaymentMethodsTable(report.PaymentMethods),
        ]);

    public ReportDocument TopProducts(TopProductsReportDto report) => new(
        "Productos más vendidos",
        Subtitle(report.Period),
        FileName("productos-mas-vendidos", report.Period),
        settings.CurrencyCode,
        [],
        [
            new ReportTable(
                "Ranking",
                [
                    new ReportColumn("#", ReportColumnFormat.Integer),
                    new ReportColumn("Producto"),
                    new ReportColumn("Categoría"),
                    new ReportColumn("Unidades", ReportColumnFormat.Integer),
                    new ReportColumn("Ingresos", ReportColumnFormat.Money),
                    new ReportColumn("Ganancia bruta", ReportColumnFormat.Money),
                    new ReportColumn("% de ingresos", ReportColumnFormat.Percent),
                ],
                report.Products
                    .Select((row, index) => new object?[]
                    {
                        index + 1, row.ProductName, row.CategoryName, row.UnitsSold, row.Revenue, row.GrossProfit, row.RevenueSharePercent,
                    })
                    .ToList()),
        ]);

    public ReportDocument Profit(ProfitReportDto report) => new(
        "Reporte de ganancias",
        Subtitle(report.Period),
        FileName("ganancias", report.Period),
        settings.CurrencyCode,
        [
            Money("Ingresos", report.Summary.Revenue),
            Money("Costo de lo vendido", report.Summary.CostOfGoodsSold),
            Money("Ganancia bruta", report.Summary.GrossProfit),
            Percent("Margen bruto", report.Summary.GrossMarginPercent),
            Money("Costo de mermas", report.Summary.WasteCost),
            Money("Costo de ajustes negativos", report.Summary.AdjustmentLossCost),
            Money("Ganancia neta", report.Summary.NetProfit),
            Percent("Margen neto", report.Summary.NetMarginPercent),
        ],
        [
            new ReportTable(
                "Por categoría",
                [
                    new ReportColumn("Categoría"),
                    new ReportColumn("Unidades", ReportColumnFormat.Integer),
                    new ReportColumn("Ingresos", ReportColumnFormat.Money),
                    new ReportColumn("Costo", ReportColumnFormat.Money),
                    new ReportColumn("Ganancia bruta", ReportColumnFormat.Money),
                    new ReportColumn("Margen", ReportColumnFormat.Percent),
                ],
                report.ByCategory
                    .Select(row => new object?[]
                    {
                        row.CategoryName, row.UnitsSold, row.Revenue, row.CostOfGoodsSold, row.GrossProfit, row.GrossMarginPercent,
                    })
                    .ToList()),
            new ReportTable(
                "Mermas y ajustes negativos",
                [
                    new ReportColumn("Fecha", ReportColumnFormat.DateTime),
                    new ReportColumn("Producto"),
                    new ReportColumn("Tipo"),
                    new ReportColumn("Cantidad", ReportColumnFormat.Integer),
                    new ReportColumn("Costo unitario", ReportColumnFormat.Money),
                    new ReportColumn("Costo total", ReportColumnFormat.Money),
                    new ReportColumn("Motivo"),
                ],
                report.Losses
                    .Select(row => new object?[]
                    {
                        ToLocal(row.OccurredAt), row.ProductName, DisplayNames.For(row.Type), row.Quantity, row.UnitCost, row.TotalCost, row.Reason,
                    })
                    .ToList()),
        ]);

    public ReportDocument InventoryRotation(InventoryRotationReportDto report) => new(
        "Rotación de inventario",
        Subtitle(report.Period),
        FileName("rotacion-inventario", report.Period),
        settings.CurrencyCode,
        [
            Money("Valor actual del inventario (a costo)", report.CurrentInventoryValue),
            Integer("Productos con bajo stock", report.Products.Count(row => row.IsLowStock)),
        ],
        [
            new ReportTable(
                "Rotación por producto",
                [
                    new ReportColumn("SKU"),
                    new ReportColumn("Producto"),
                    new ReportColumn("Categoría"),
                    new ReportColumn("Unidades vendidas", ReportColumnFormat.Integer),
                    new ReportColumn("Costo de lo vendido", ReportColumnFormat.Money),
                    new ReportColumn("Stock inicial", ReportColumnFormat.Integer),
                    new ReportColumn("Stock final", ReportColumnFormat.Integer),
                    new ReportColumn("Inventario promedio", ReportColumnFormat.Money),
                    new ReportColumn("Rotación", ReportColumnFormat.Decimal),
                    new ReportColumn("Días de inventario", ReportColumnFormat.Decimal),
                    new ReportColumn("Stock actual", ReportColumnFormat.Integer),
                    new ReportColumn("Stock mínimo", ReportColumnFormat.Integer),
                ],
                report.Products
                    .Select(row => new object?[]
                    {
                        row.Sku, row.ProductName, row.CategoryName, row.UnitsSold, row.CostOfGoodsSold, row.OpeningStock, row.ClosingStock,
                        row.AverageInventoryValue, row.TurnoverRate, row.DaysOfInventory, row.CurrentStock, row.MinimumStock,
                    })
                    .ToList()),
        ]);

    public ReportDocument LowStock(IReadOnlyList<LowStockRow> rows, ReportPeriodDto period) => new(
        "Productos con bajo stock",
        $"Generado: {ToLocal(generatedAtUtc).ToString("dd/MM/yyyy HH:mm", DateCulture)}",
        $"bajo-stock-{period.To:yyyyMMdd}",
        settings.CurrencyCode,
        [Integer("Productos en alerta", rows.Count)],
        [
            new ReportTable(
                "Bajo stock",
                [
                    new ReportColumn("SKU"),
                    new ReportColumn("Producto"),
                    new ReportColumn("Categoría"),
                    new ReportColumn("Marca"),
                    new ReportColumn("Stock actual", ReportColumnFormat.Integer),
                    new ReportColumn("Stock mínimo", ReportColumnFormat.Integer),
                    new ReportColumn("Sugerido a pedir", ReportColumnFormat.Integer),
                    new ReportColumn("En alerta desde", ReportColumnFormat.DateTime),
                ],
                rows
                    .Select(row => new object?[]
                    {
                        row.Sku, row.ProductName, row.CategoryName, row.BrandName, row.CurrentStock, row.MinimumStock,
                        row.SuggestedOrderQuantity, row.AlertSince is { } since ? ToLocal(since) : null,
                    })
                    .ToList()),
        ]);

    private static ReportTable PaymentMethodsTable(IReadOnlyList<PaymentMethodBreakdown> paymentMethods) => new(
        "Métodos de pago",
        [
            new ReportColumn("Método"),
            new ReportColumn("Ventas", ReportColumnFormat.Integer),
            new ReportColumn("Ingresos", ReportColumnFormat.Money),
            new ReportColumn("% de ingresos", ReportColumnFormat.Percent),
        ],
        paymentMethods
            .Select(row => new object?[] { DisplayNames.For(row.PaymentMethod), row.SalesCount, row.Revenue, row.RevenueSharePercent })
            .ToList());

    private string Subtitle(ReportPeriodDto period) =>
        $"{settings.BusinessName} · Periodo: {period.From.ToString("dd/MM/yyyy", DateCulture)} al {period.To.ToString("dd/MM/yyyy", DateCulture)}"
        + $" · Generado: {ToLocal(generatedAtUtc).ToString("dd/MM/yyyy HH:mm", DateCulture)}";

    private static string FileName(string stem, ReportPeriodDto period) => $"{stem}-{period.From:yyyyMMdd}-{period.To:yyyyMMdd}";

    private static string GranularityHeader(ReportGranularity granularity) => granularity switch
    {
        ReportGranularity.Week => "Semana (inicio)",
        ReportGranularity.Month => "Mes",
        _ => "Día",
    };

    private DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), settings.TimeZone);

    private static ReportMetric Money(string label, decimal value) => new(label, value, ReportColumnFormat.Money);

    private static ReportMetric Percent(string label, decimal value) => new(label, value, ReportColumnFormat.Percent);

    private static ReportMetric Integer(string label, int value) => new(label, value, ReportColumnFormat.Integer);
}
