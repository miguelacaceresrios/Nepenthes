using GymDrinks.Application.Reports.Calculations;
using GymDrinks.Domain.Inventory;
using GymDrinks.Domain.Sales;

namespace GymDrinks.Application.Tests.Reports;

public sealed class ReportCalculatorTests
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");

    [Fact]
    public void ProfitCalculator_ComputesGrossAndNetProfit()
    {
        SaleLineRecord[] lines =
        [
            Line(saleId: 1, productId: 1, quantity: 2, price: 2500m, cost: 1000m),
            Line(saleId: 1, productId: 2, quantity: 1, price: 8000m, cost: 5000m),
            Line(saleId: 2, productId: 1, quantity: 4, price: 2500m, cost: 1000m),
        ];
        StockLossRecord[] losses =
        [
            new(1, "Agua", Utc(2026, 3, 5, 18), MovementType.Waste, 2, 1000m, "Envase roto"),
            new(2, "Energética", Utc(2026, 3, 6, 18), MovementType.AdjustmentOut, 1, 5000m, "Faltante en conteo"),
        ];

        var summary = ProfitCalculator.Calculate(lines, losses);

        summary.Revenue.ShouldBe(23000m);
        summary.CostOfGoodsSold.ShouldBe(11000m);
        summary.GrossProfit.ShouldBe(12000m);
        summary.GrossMarginPercent.ShouldBe(52.17m);
        summary.WasteCost.ShouldBe(2000m);
        summary.AdjustmentLossCost.ShouldBe(5000m);
        summary.NetProfit.ShouldBe(5000m);
        summary.SalesCount.ShouldBe(2);
        summary.UnitsSold.ShouldBe(7);
        summary.AverageTicket.ShouldBe(11500m);
    }

    [Fact]
    public void ProfitCalculator_WithoutSales_ReturnsZeroMargins()
    {
        var summary = ProfitCalculator.Calculate([], []);

        summary.GrossMarginPercent.ShouldBe(0m);
        summary.AverageTicket.ShouldBe(0m);
    }

    [Fact]
    public void BuildTimeSeries_GroupsByBusinessLocalDayAndFillsEmptyDays()
    {
        SaleLineRecord[] lines =
        [
            // 02:00 UTC del 11 de marzo = 21:00 del 10 de marzo en Bogotá (UTC-5).
            Line(saleId: 1, productId: 1, quantity: 1, price: 2500m, cost: 1000m, soldAtUtc: Utc(2026, 3, 11, 2)),
            Line(saleId: 2, productId: 1, quantity: 2, price: 2500m, cost: 1000m, soldAtUtc: Utc(2026, 3, 12, 15)),
        ];

        var series = SalesCalculators.BuildTimeSeries(lines, new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 12), ReportGranularity.Day, Bogota);

        series.Select(point => point.PeriodStart).ShouldBe([new DateOnly(2026, 3, 10), new DateOnly(2026, 3, 11), new DateOnly(2026, 3, 12)]);
        series.Select(point => point.Revenue).ShouldBe([2500m, 0m, 5000m]);
        series[2].GrossProfit.ShouldBe(3000m);
    }

    [Fact]
    public void BuildTimeSeries_WeeksStartOnMonday()
    {
        // 15 de marzo de 2026 es domingo y 16 de marzo es lunes.
        SaleLineRecord[] lines =
        [
            Line(saleId: 1, productId: 1, quantity: 1, price: 1000m, cost: 500m, soldAtUtc: Utc(2026, 3, 15, 15)),
            Line(saleId: 2, productId: 1, quantity: 1, price: 1000m, cost: 500m, soldAtUtc: Utc(2026, 3, 16, 15)),
        ];

        var series = SalesCalculators.BuildTimeSeries(lines, new DateOnly(2026, 3, 9), new DateOnly(2026, 3, 22), ReportGranularity.Week, Bogota);

        series.Select(point => point.PeriodStart).ShouldBe([new DateOnly(2026, 3, 9), new DateOnly(2026, 3, 16)]);
        series.Select(point => point.SalesCount).ShouldBe([1, 1]);
    }

    [Fact]
    public void TopProducts_OrdersByUnitsThenRevenueAndComputesShare()
    {
        SaleLineRecord[] lines =
        [
            Line(saleId: 1, productId: 1, quantity: 5, price: 2000m, cost: 1000m, productName: "Agua"),
            Line(saleId: 2, productId: 2, quantity: 5, price: 8000m, cost: 5000m, productName: "Energética"),
            Line(saleId: 3, productId: 3, quantity: 1, price: 10000m, cost: 7000m, productName: "Proteína"),
        ];

        var top = SalesCalculators.TopProducts(lines, limit: 2);

        top.Select(row => row.ProductName).ShouldBe(["Energética", "Agua"]);
        top[0].RevenueSharePercent.ShouldBe(66.67m);
        top[0].GrossProfit.ShouldBe(15000m);
    }

    [Fact]
    public void ByPaymentMethod_IncludesEveryMethodEvenWithoutSales()
    {
        SaleLineRecord[] lines = [Line(saleId: 1, productId: 1, quantity: 2, price: 2500m, cost: 1000m, paymentMethod: PaymentMethod.Transfer)];

        var breakdown = SalesCalculators.ByPaymentMethod(lines);

        breakdown.Count.ShouldBe(3);
        breakdown.Single(row => row.PaymentMethod == PaymentMethod.Transfer).RevenueSharePercent.ShouldBe(100m);
        breakdown.Single(row => row.PaymentMethod == PaymentMethod.Cash).Revenue.ShouldBe(0m);
    }

    [Fact]
    public void InventoryRotation_ComputesTurnoverAndDaysOfInventory()
    {
        ProductStockSnapshot[] snapshots =
        [
            new(1, "AGU", "Agua", "Agua", CostPrice: 1000m, OpeningStock: 40, ClosingStock: 20, CurrentStock: 20, MinimumStock: 10, IsActive: true),
            new(2, "OLD", "Descontinuado", "Agua", 1000m, 0, 0, 0, 0, IsActive: false),
        ];
        SaleLineRecord[] lines = [Line(saleId: 1, productId: 1, quantity: 60, price: 2500m, cost: 1000m)];

        var rows = InventoryRotationCalculator.Calculate(snapshots, lines, periodDays: 30);

        var water = rows.ShouldHaveSingleItem();
        water.CostOfGoodsSold.ShouldBe(60000m);
        water.AverageInventoryValue.ShouldBe(30000m);
        water.TurnoverRate.ShouldBe(2m);
        water.DaysOfInventory.ShouldBe(15m);
    }

    [Fact]
    public void InventoryRotation_WithoutInventory_HasNoTurnover()
    {
        ProductStockSnapshot[] snapshots = [new(1, "AGU", "Agua", "Agua", 1000m, 0, 0, 0, 5, IsActive: true)];

        var row = InventoryRotationCalculator.Calculate(snapshots, [], periodDays: 30).ShouldHaveSingleItem();

        row.TurnoverRate.ShouldBeNull();
        row.DaysOfInventory.ShouldBeNull();
        row.IsLowStock.ShouldBeTrue();
    }

    private static SaleLineRecord Line(
        int saleId,
        int productId,
        int quantity,
        decimal price,
        decimal cost,
        DateTime? soldAtUtc = null,
        string productName = "Producto",
        PaymentMethod paymentMethod = PaymentMethod.Cash) =>
        new(saleId, soldAtUtc ?? Utc(2026, 3, 10, 15), productId, productName, "Categoría", quantity, price, cost, paymentMethod);

    private static DateTime Utc(int year, int month, int day, int hour) => new(year, month, day, hour, 0, 0, DateTimeKind.Utc);
}
