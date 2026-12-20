using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;
using static Nepenthes.Domain.Tests.TestData;

namespace Nepenthes.Domain.Tests;

public sealed class PurchaseTests
{
    [Fact]
    public void Register_AddsStockUpdatesCostAndComputesTotal()
    {
        var water = Product(cost: 1000m, stock: 10);
        var energy = Product(cost: 5000m);

        var purchase = Purchase.Register(
            Supplier(),
            "FAC-1",
            new DateOnly(2026, 3, 10),
            null,
            [new PurchaseLine(water, 10, 1200m), new PurchaseLine(energy, 6, 5100m)],
            AdminId,
            Now);

        purchase.Total.ShouldBe(42600m);
        purchase.Status.ShouldBe(PurchaseStatus.Received);
        water.CurrentStock.ShouldBe(20);
        water.CostPrice.ShouldBe(1100m);
        energy.CurrentStock.ShouldBe(6);
        purchase.StockMovements.Count.ShouldBe(2);
    }

    [Fact]
    public void Register_WithRepeatedProduct_Throws()
    {
        var water = Product();

        Should.Throw<DomainException>(() => Purchase.Register(
                Supplier(), null, new DateOnly(2026, 3, 10), null, [new PurchaseLine(water, 1, 1m), new PurchaseLine(water, 2, 1m)], AdminId, Now))
            .Code.ShouldBe("purchase.duplicate_product");
    }

    [Fact]
    public void Register_WithInactiveSupplier_Throws()
    {
        var supplier = Supplier();
        supplier.SetActive(false);

        Should.Throw<DomainException>(() => Purchase.Register(
                supplier, null, new DateOnly(2026, 3, 10), null, [new PurchaseLine(Product(), 1, 1m)], AdminId, Now))
            .Code.ShouldBe("supplier.inactive");
    }

    [Fact]
    public void Void_WhenUnitsWereAlreadySold_ThrowsAndKeepsPurchase()
    {
        var water = Product();
        var purchase = Purchase.Register(Supplier(), null, new DateOnly(2026, 3, 10), null, [new PurchaseLine(water, 5, 1000m)], AdminId, Now);
        Sale.Create(CashierId, Now, [new SaleLine(water, 3)], PaymentMethod.Cash, null);

        Should.Throw<DomainException>(() => purchase.Void(AdminId, "Factura equivocada", Now)).Code.ShouldBe("inventory.insufficient_stock");
        purchase.Status.ShouldBe(PurchaseStatus.Received);
    }

    [Fact]
    public void Void_RemovesReceivedStock()
    {
        var water = Product();
        var purchase = Purchase.Register(Supplier(), null, new DateOnly(2026, 3, 10), null, [new PurchaseLine(water, 5, 1000m)], AdminId, Now);

        purchase.Void(AdminId, "Factura equivocada", Now);

        water.CurrentStock.ShouldBe(0);
        purchase.Status.ShouldBe(PurchaseStatus.Voided);
    }
}

public sealed class UserTests
{
    [Fact]
    public void RegisterFailedLogin_LocksAccountAfterMaxAttempts()
    {
        var user = new User("Ana Pérez", "ana", "hash", UserRole.Cashier);

        var lockedEarly = Enumerable.Range(0, 4).Select(_ => user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15))).Any(locked => locked);
        var lockedNow = user.RegisterFailedLogin(Now, 5, TimeSpan.FromMinutes(15));

        lockedEarly.ShouldBeFalse();
        lockedNow.ShouldBeTrue();
        user.IsLockedOut(Now.AddMinutes(14)).ShouldBeTrue();
        user.IsLockedOut(Now.AddMinutes(16)).ShouldBeFalse();
    }

    [Fact]
    public void NewUser_MustChangePasswordAndHasNormalizedUsername()
    {
        var user = new User("Ana Pérez", "  Ana.Perez ", "hash", UserRole.Cashier);

        user.Username.ShouldBe("ana.perez");
        user.MustChangePassword.ShouldBeTrue();
    }
}
