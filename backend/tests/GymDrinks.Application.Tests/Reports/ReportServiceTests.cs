using GymDrinks.Application.Purchasing.Purchases;
using GymDrinks.Application.Reports;
using GymDrinks.Application.Sales;
using GymDrinks.Application.Tests.Support;
using GymDrinks.Domain.Sales;

namespace GymDrinks.Application.Tests.Reports;

public sealed class ReportServiceTests
{
    [Fact]
    public async Task Reports_ExcludeVoidedSalesAndReconstructStockFromMovements()
    {
        await using var database = await TestDatabase.CreateAsync();
        var cancellationToken = TestContext.Current.CancellationToken;
        var supplier = await database.AddSupplierAsync();
        var water = await database.AddProductAsync("AGU-600", cost: 1000m, price: 2500m, stock: 0, minimumStock: 5);
        var sales = database.CreateSaleService();

        // 10 de marzo, 10:00 en Bogotá.
        await database.CreatePurchaseService().RegisterAsync(
            new RegisterPurchaseRequest(supplier.Id, "FAC-1", new DateOnly(2026, 3, 10), null, [new PurchaseItemRequest(water.Id, 20, 1000m)]),
            cancellationToken);

        database.Time.Advance(TimeSpan.FromDays(1));
        await sales.RegisterAsync(new RegisterSaleRequest([new SaleItemRequest(water.Id, 4)], PaymentMethod.Cash, null, null), cancellationToken);
        var voided = await sales.RegisterAsync(new RegisterSaleRequest([new SaleItemRequest(water.Id, 3)], PaymentMethod.Card, null, null), cancellationToken);
        await sales.VoidAsync(voided.Id, new VoidSaleRequest("Venta duplicada"), cancellationToken);

        database.Time.Advance(TimeSpan.FromDays(1));
        await sales.RegisterAsync(new RegisterSaleRequest([new SaleItemRequest(water.Id, 6)], PaymentMethod.Transfer, null, null), cancellationToken);

        var reports = database.CreateReportService();
        var query = new ReportRangeQuery { From = new DateOnly(2026, 3, 11), To = new DateOnly(2026, 3, 12) };

        var salesReport = await reports.GetSalesAsync(query, cancellationToken);
        var rotation = await reports.GetInventoryRotationAsync(query, cancellationToken);

        salesReport.Summary.SalesCount.ShouldBe(2);
        salesReport.Summary.UnitsSold.ShouldBe(10);
        salesReport.Summary.Revenue.ShouldBe(25000m);
        salesReport.Summary.GrossProfit.ShouldBe(15000m);
        salesReport.Series.Select(point => point.UnitsSold).ShouldBe([4, 6]);

        var waterRotation = rotation.Products.ShouldHaveSingleItem();
        waterRotation.OpeningStock.ShouldBe(20);
        waterRotation.ClosingStock.ShouldBe(10);
        waterRotation.UnitsSold.ShouldBe(10);
        waterRotation.TurnoverRate.ShouldBe(0.67m);
        rotation.CurrentInventoryValue.ShouldBe(10000m);
    }
}
