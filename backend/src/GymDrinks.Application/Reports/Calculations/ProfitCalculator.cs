using GymDrinks.Domain.Inventory;

namespace GymDrinks.Application.Reports.Calculations;

public sealed record ProfitSummary(
    decimal Revenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal GrossMarginPercent,
    decimal WasteCost,
    decimal AdjustmentLossCost,
    decimal NetProfit,
    decimal NetMarginPercent,
    int SalesCount,
    int UnitsSold,
    decimal AverageTicket);

public sealed record CategoryProfitRow(
    string CategoryName,
    int UnitsSold,
    decimal Revenue,
    decimal CostOfGoodsSold,
    decimal GrossProfit,
    decimal GrossMarginPercent);

public static class ProfitCalculator
{
    /// <summary>
    /// Ganancia bruta = ingresos − costo de lo vendido.
    /// Ganancia neta = bruta − costo de mermas − costo de ajustes negativos de inventario.
    /// </summary>
    public static ProfitSummary Calculate(IEnumerable<SaleLineRecord> saleLines, IEnumerable<StockLossRecord> stockLosses)
    {
        var lines = saleLines as IReadOnlyCollection<SaleLineRecord> ?? saleLines.ToList();
        var losses = stockLosses as IReadOnlyCollection<StockLossRecord> ?? stockLosses.ToList();

        var revenue = lines.Sum(line => line.UnitPrice * line.Quantity);
        var costOfGoodsSold = lines.Sum(line => line.UnitCost * line.Quantity);
        var grossProfit = revenue - costOfGoodsSold;

        var wasteCost = losses.Where(loss => loss.Type == MovementType.Waste).Sum(loss => loss.UnitCost * loss.Quantity);
        var adjustmentLossCost = losses.Where(loss => loss.Type == MovementType.AdjustmentOut).Sum(loss => loss.UnitCost * loss.Quantity);
        var netProfit = grossProfit - wasteCost - adjustmentLossCost;

        var salesCount = lines.Select(line => line.SaleId).Distinct().Count();

        return new ProfitSummary(
            Round(revenue),
            Round(costOfGoodsSold),
            Round(grossProfit),
            Percentage(grossProfit, revenue),
            Round(wasteCost),
            Round(adjustmentLossCost),
            Round(netProfit),
            Percentage(netProfit, revenue),
            salesCount,
            lines.Sum(line => line.Quantity),
            salesCount == 0 ? 0 : Round(revenue / salesCount));
    }

    public static IReadOnlyList<CategoryProfitRow> ByCategory(IEnumerable<SaleLineRecord> saleLines) =>
        saleLines
            .GroupBy(line => line.CategoryName)
            .Select(group =>
            {
                var revenue = group.Sum(line => line.UnitPrice * line.Quantity);
                var cost = group.Sum(line => line.UnitCost * line.Quantity);
                return new CategoryProfitRow(
                    group.Key,
                    group.Sum(line => line.Quantity),
                    Round(revenue),
                    Round(cost),
                    Round(revenue - cost),
                    Percentage(revenue - cost, revenue));
            })
            .OrderByDescending(row => row.GrossProfit)
            .ToList();

    internal static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    internal static decimal Percentage(decimal part, decimal total) =>
        total == 0 ? 0 : Math.Round(part / total * 100, 2, MidpointRounding.AwayFromZero);
}
