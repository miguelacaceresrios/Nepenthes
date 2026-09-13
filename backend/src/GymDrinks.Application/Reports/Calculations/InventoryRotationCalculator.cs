namespace GymDrinks.Application.Reports.Calculations;

public sealed record InventoryRotationRow(
    int ProductId,
    string Sku,
    string ProductName,
    string CategoryName,
    int UnitsSold,
    decimal CostOfGoodsSold,
    int OpeningStock,
    int ClosingStock,
    decimal AverageInventoryValue,
    decimal? TurnoverRate,
    decimal? DaysOfInventory,
    int CurrentStock,
    int MinimumStock,
    bool IsLowStock);

public static class InventoryRotationCalculator
{
    /// <summary>
    /// Rotación = costo de lo vendido ÷ inventario promedio valorizado, donde el inventario promedio es
    /// (stock inicial + stock final) ÷ 2 al costo actual. Días de inventario = días del periodo ÷ rotación.
    /// Se omiten productos inactivos sin ventas en el periodo.
    /// </summary>
    public static IReadOnlyList<InventoryRotationRow> Calculate(
        IEnumerable<ProductStockSnapshot> snapshots,
        IEnumerable<SaleLineRecord> saleLines,
        int periodDays)
    {
        var salesByProduct = saleLines
            .GroupBy(line => line.ProductId)
            .ToDictionary(
                group => group.Key,
                group => (Units: group.Sum(line => line.Quantity), Cost: group.Sum(line => line.UnitCost * line.Quantity)));

        var rows = new List<InventoryRotationRow>();

        foreach (var snapshot in snapshots)
        {
            var sales = salesByProduct.GetValueOrDefault(snapshot.ProductId);
            if (!snapshot.IsActive && sales.Units == 0)
            {
                continue;
            }

            var averageInventoryValue = (snapshot.OpeningStock + snapshot.ClosingStock) / 2m * snapshot.CostPrice;

            decimal? turnover = averageInventoryValue > 0
                ? Math.Round(sales.Cost / averageInventoryValue, 2, MidpointRounding.AwayFromZero)
                : null;

            decimal? daysOfInventory = turnover is > 0
                ? Math.Round(periodDays / turnover.Value, 1, MidpointRounding.AwayFromZero)
                : null;

            rows.Add(new InventoryRotationRow(
                snapshot.ProductId,
                snapshot.Sku,
                snapshot.ProductName,
                snapshot.CategoryName,
                sales.Units,
                ProfitCalculator.Round(sales.Cost),
                snapshot.OpeningStock,
                snapshot.ClosingStock,
                ProfitCalculator.Round(averageInventoryValue),
                turnover,
                daysOfInventory,
                snapshot.CurrentStock,
                snapshot.MinimumStock,
                snapshot.CurrentStock <= snapshot.MinimumStock));
        }

        return rows
            .OrderByDescending(row => row.TurnoverRate ?? -1)
            .ThenByDescending(row => row.UnitsSold)
            .ToList();
    }
}
