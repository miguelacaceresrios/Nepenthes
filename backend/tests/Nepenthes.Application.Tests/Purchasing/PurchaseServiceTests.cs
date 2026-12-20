using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Purchasing.Purchases;
using Nepenthes.Application.Tests.Support;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Tests.Purchasing;

public sealed class PurchaseServiceTests
{
    [Fact]
    public async Task RegisterAsync_AddsStockUpdatesAverageCostAndResolvesAlert()
    {
        await using var database = await TestDatabase.CreateAsync();
        var supplier = await database.AddSupplierAsync();
        var water = await database.AddProductAsync("AGU-600", cost: 1000m, price: 2500m, stock: 4, minimumStock: 5);
        await database.CreateSaleService().RegisterAsync(
            new Application.Sales.RegisterSaleRequest([new Application.Sales.SaleItemRequest(water.Id, 1)], Domain.Sales.PaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken);

        var purchase = await database.CreatePurchaseService().RegisterAsync(
            new RegisterPurchaseRequest(supplier.Id, "FAC-001", new DateOnly(2026, 3, 10), null, [new PurchaseItemRequest(water.Id, 12, 1400m)]),
            TestContext.Current.CancellationToken);

        purchase.Total.ShouldBe(16800m);
        purchase.Status.ShouldBe(PurchaseStatus.Received);

        await using var verification = database.CreateContext();
        var product = await verification.Products.SingleAsync(item => item.Id == water.Id, TestContext.Current.CancellationToken);
        product.CurrentStock.ShouldBe(15);
        product.CostPrice.ShouldBe(1320m);
        (await verification.InventoryMovements.CountAsync(movement => movement.PurchaseId == purchase.Id && movement.Type == MovementType.PurchaseReceipt, TestContext.Current.CancellationToken))
            .ShouldBe(1);
        (await verification.StockAlerts.SingleAsync(TestContext.Current.CancellationToken)).ResolvedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task RegisterAsync_SameInvoiceTwice_IsRejected()
    {
        await using var database = await TestDatabase.CreateAsync();
        var supplier = await database.AddSupplierAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 0, minimumStock: 0);
        var service = database.CreatePurchaseService();
        var request = new RegisterPurchaseRequest(supplier.Id, "FAC-001", new DateOnly(2026, 3, 10), null, [new PurchaseItemRequest(water.Id, 5, 1000m)]);

        await service.RegisterAsync(request, TestContext.Current.CancellationToken);

        (await Should.ThrowAsync<ConflictException>(() => service.RegisterAsync(request, TestContext.Current.CancellationToken)))
            .Code.ShouldBe("purchase.duplicate_invoice");
    }

    [Fact]
    public async Task VoidAsync_RemovesStockAndAllowsReRegisteringTheInvoice()
    {
        await using var database = await TestDatabase.CreateAsync();
        var supplier = await database.AddSupplierAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 0, minimumStock: 0);
        var service = database.CreatePurchaseService();
        var request = new RegisterPurchaseRequest(supplier.Id, "FAC-001", new DateOnly(2026, 3, 10), null, [new PurchaseItemRequest(water.Id, 5, 1000m)]);
        var purchase = await service.RegisterAsync(request, TestContext.Current.CancellationToken);

        var voided = await service.VoidAsync(purchase.Id, new VoidPurchaseRequest("Cantidades mal digitadas"), TestContext.Current.CancellationToken);
        var reRegistered = await service.RegisterAsync(request, TestContext.Current.CancellationToken);

        voided.Status.ShouldBe(PurchaseStatus.Voided);
        reRegistered.Status.ShouldBe(PurchaseStatus.Received);
        await using var verification = database.CreateContext();
        (await verification.Products.SingleAsync(item => item.Id == water.Id, TestContext.Current.CancellationToken)).CurrentStock.ShouldBe(5);
    }
}
