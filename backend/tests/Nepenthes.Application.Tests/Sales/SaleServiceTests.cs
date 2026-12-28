using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Sales;
using Nepenthes.Application.Tests.Support;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Tests.Sales;

public sealed class SaleServiceTests
{
    [Fact]
    public async Task RegisterAsync_DeductsStockRecordsMovementsAndOpensLowStockAlert()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", cost: 1000m, price: 2500m, stock: 8, minimumStock: 5);
        database.SignInAsCashier();

        var sale = await database.CreateSaleService().RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 3)], PaymentMethod.Cash, 10000m, null),
            TestContext.Current.CancellationToken);

        sale.Number.ShouldBe(Sale.FormatNumber(sale.Id));
        sale.Total.ShouldBe(7500m);
        sale.ChangeGiven.ShouldBe(2500m);
        sale.CashierId.ShouldBe(database.CashierId);

        await using var verification = database.CreateContext();
        (await verification.Products.SingleAsync(product => product.Id == water.Id, TestContext.Current.CancellationToken)).CurrentStock.ShouldBe(5);
        (await verification.InventoryMovements.SingleAsync(movement => movement.SaleId == sale.Id, TestContext.Current.CancellationToken))
            .ShouldSatisfyAllConditions(
                movement => movement.Type.ShouldBe(MovementType.Sale),
                movement => movement.Quantity.ShouldBe(-3),
                movement => movement.StockAfter.ShouldBe(5));
        (await verification.StockAlerts.SingleAsync(TestContext.Current.CancellationToken)).ResolvedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RegisterAsync_WithInsufficientStock_PersistsNothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 10, minimumStock: 2);
        var energy = await database.AddProductAsync("RB-250", 5000m, 8000m, stock: 1, minimumStock: 0);
        database.SignInAsCashier();

        await Should.ThrowAsync<DomainException>(() => database.CreateSaleService().RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 2), new SaleItemRequest(energy.Id, 2)], PaymentMethod.Card, null, null),
            TestContext.Current.CancellationToken));

        await using var verification = database.CreateContext();
        (await verification.Sales.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(0);
        (await verification.Products.SingleAsync(product => product.Id == water.Id, TestContext.Current.CancellationToken)).CurrentStock.ShouldBe(10);
    }

    [Fact]
    public async Task RegisterAsync_RepeatedRequest_ReturnsTheSameSaleAndDeductsStockOnce()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 3, minimumStock: 0);
        database.SignInAsCashier();
        var request = new RegisterSaleRequest([new SaleItemRequest(water.Id, 3)], PaymentMethod.Cash, 10000m, null, Guid.NewGuid());

        var first = await database.CreateSaleService().RegisterAsync(request, TestContext.Current.CancellationToken);
        // Ya no queda stock: si intentara vender de nuevo, fallaría.
        var second = await database.CreateSaleService().RegisterAsync(request, TestContext.Current.CancellationToken);

        second.Id.ShouldBe(first.Id);
        await using var verification = database.CreateContext();
        (await verification.Sales.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(1);
        (await verification.Products.SingleAsync(TestContext.Current.CancellationToken)).CurrentStock.ShouldBe(0);
    }

    [Fact]
    public async Task RegisterAsync_SameRequestIdWithOtherContentOrCashier_IsRejected()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 10, minimumStock: 0);
        database.SignInAsCashier();
        var request = new RegisterSaleRequest([new SaleItemRequest(water.Id, 1)], PaymentMethod.Card, null, null, Guid.NewGuid());
        await database.CreateSaleService().RegisterAsync(request, TestContext.Current.CancellationToken);

        var changed = request with { Items = [new SaleItemRequest(water.Id, 2)] };
        (await Should.ThrowAsync<ConflictException>(() => database.CreateSaleService().RegisterAsync(changed, TestContext.Current.CancellationToken)))
            .Code.ShouldBe("sale.request_reused");

        database.SignInAsAdmin();
        (await Should.ThrowAsync<ConflictException>(() => database.CreateSaleService().RegisterAsync(request, TestContext.Current.CancellationToken)))
            .Code.ShouldBe("sale.request_reused");
    }

    [Fact]
    public async Task RegisterAsync_WithUnknownProduct_ThrowsNotFound()
    {
        await using var database = await TestDatabase.CreateAsync();

        await Should.ThrowAsync<NotFoundException>(() => database.CreateSaleService().RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(9999, 1)], PaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task VoidAsync_RestoresStockResolvesAlertAndWritesAudit()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 6, minimumStock: 5);
        database.SignInAsCashier();
        var service = database.CreateSaleService();
        var sale = await service.RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 2)], PaymentMethod.Transfer, null, null),
            TestContext.Current.CancellationToken);

        database.Time.Advance(TimeSpan.FromMinutes(10));
        var voided = await service.VoidAsync(sale.Id, new VoidSaleRequest("Cliente cambió de producto"), TestContext.Current.CancellationToken);

        voided.Status.ShouldBe(SaleStatus.Voided);
        voided.VoidReason.ShouldBe("Cliente cambió de producto");
        voided.CanVoid.ShouldBeFalse();

        await using var verification = database.CreateContext();
        (await verification.Products.SingleAsync(product => product.Id == water.Id, TestContext.Current.CancellationToken)).CurrentStock.ShouldBe(6);
        (await verification.StockAlerts.SingleAsync(TestContext.Current.CancellationToken)).ResolvedAt.ShouldNotBeNull();
        var audit = await verification.AuditLogs.SingleAsync(TestContext.Current.CancellationToken);
        audit.Action.ShouldBe(AuditAction.SaleVoided);
        audit.UserId.ShouldBe(database.CashierId);
        audit.Reason.ShouldBe("Cliente cambió de producto");
    }

    [Fact]
    public async Task VoidAsync_ByCashierAfterWindow_IsForbidden()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 10, minimumStock: 2);
        database.SignInAsCashier();
        var service = database.CreateSaleService(cashierVoidWindowMinutes: 30);
        var sale = await service.RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 1)], PaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken);

        database.Time.Advance(TimeSpan.FromMinutes(31));

        await Should.ThrowAsync<ForbiddenException>(() =>
            service.VoidAsync(sale.Id, new VoidSaleRequest("Me equivoqué de producto"), TestContext.Current.CancellationToken));

        database.SignInAsAdmin();
        var voided = await service.VoidAsync(sale.Id, new VoidSaleRequest("Autorizado por administración"), TestContext.Current.CancellationToken);
        voided.Status.ShouldBe(SaleStatus.Voided);
    }

    [Fact]
    public async Task RegisterAsync_AsCorrection_RequiresVoidedOriginalAndLinksBothSales()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 10, minimumStock: 2);
        database.SignInAsCashier();
        var service = database.CreateSaleService();
        var original = await service.RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 3)], PaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken);
        var correction = new RegisterSaleRequest([new SaleItemRequest(water.Id, 2)], PaymentMethod.Cash, null, original.Id);

        await Should.ThrowAsync<ConflictException>(() => service.RegisterAsync(correction, TestContext.Current.CancellationToken));

        await service.VoidAsync(original.Id, new VoidSaleRequest("Eran dos unidades"), TestContext.Current.CancellationToken);
        var replacement = await service.RegisterAsync(correction, TestContext.Current.CancellationToken);
        var reloadedOriginal = await service.GetAsync(original.Id, TestContext.Current.CancellationToken);

        replacement.ReplacesSaleId.ShouldBe(original.Id);
        reloadedOriginal.ReplacedBySaleId.ShouldBe(replacement.Id);
    }

    [Fact]
    public async Task GetAsync_CashierCannotSeeAnotherCashiersSale()
    {
        await using var database = await TestDatabase.CreateAsync();
        var water = await database.AddProductAsync("AGU-600", 1000m, 2500m, stock: 10, minimumStock: 2);
        var service = database.CreateSaleService();
        var adminSale = await service.RegisterAsync(
            new RegisterSaleRequest([new SaleItemRequest(water.Id, 1)], PaymentMethod.Cash, null, null),
            TestContext.Current.CancellationToken);

        database.SignInAsCashier();

        await Should.ThrowAsync<ForbiddenException>(() => service.GetAsync(adminSale.Id, TestContext.Current.CancellationToken));
    }
}
