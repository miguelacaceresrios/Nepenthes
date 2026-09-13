using GymDrinks.Domain.Common;
using GymDrinks.Domain.Identity;
using GymDrinks.Domain.Inventory;
using GymDrinks.Domain.Sales;
using static GymDrinks.Domain.Tests.TestData;

namespace GymDrinks.Domain.Tests;

public sealed class SaleTests
{
    [Fact]
    public void Create_FreezesPricesAndCostsAndDeductsStock()
    {
        var water = Product("Agua", cost: 1000m, price: 2500m, stock: 10);
        var energy = Product("Energética", cost: 5000m, price: 8000m, stock: 4);

        var sale = Sale.Create(CashierId, Now, [new SaleLine(water, 2), new SaleLine(energy, 1)], PaymentMethod.Card, amountReceived: null);

        sale.Total.ShouldBe(13000m);
        sale.Status.ShouldBe(SaleStatus.Completed);
        sale.Items.Count.ShouldBe(2);
        sale.Items[0].UnitCost.ShouldBe(1000m);
        sale.StockMovements.ShouldAllBe(movement => movement.Type == MovementType.Sale);
        water.CurrentStock.ShouldBe(8);
        energy.CurrentStock.ShouldBe(3);
    }

    [Fact]
    public void Create_MergesRepeatedLinesOfTheSameProduct()
    {
        var water = Product(price: 2500m, stock: 10);

        var sale = Sale.Create(CashierId, Now, [new SaleLine(water, 1), new SaleLine(water, 2)], PaymentMethod.Transfer, null);

        sale.Items.ShouldHaveSingleItem().Quantity.ShouldBe(3);
        sale.StockMovements.ShouldHaveSingleItem().Quantity.ShouldBe(-3);
    }

    [Fact]
    public void Create_WithCash_CalculatesChange()
    {
        var water = Product(price: 2500m, stock: 10);

        var sale = Sale.Create(CashierId, Now, [new SaleLine(water, 3)], PaymentMethod.Cash, amountReceived: 10000m);

        sale.AmountReceived.ShouldBe(10000m);
        sale.ChangeGiven.ShouldBe(2500m);
    }

    [Fact]
    public void Create_WithCashLowerThanTotal_Throws()
    {
        var water = Product(price: 2500m, stock: 10);

        Should.Throw<DomainException>(() => Sale.Create(CashierId, Now, [new SaleLine(water, 3)], PaymentMethod.Cash, 5000m))
            .Code.ShouldBe("sale.insufficient_payment");
    }

    [Fact]
    public void Create_WithoutLines_Throws()
    {
        Should.Throw<DomainException>(() => Sale.Create(CashierId, Now, [], PaymentMethod.Cash, null))
            .Code.ShouldBe("sale.empty");
    }

    [Fact]
    public void Create_WithInsufficientStock_Throws()
    {
        var water = Product(stock: 1);

        Should.Throw<DomainException>(() => Sale.Create(CashierId, Now, [new SaleLine(water, 2)], PaymentMethod.Cash, null))
            .Code.ShouldBe("inventory.insufficient_stock");
    }

    [Fact]
    public void PriceChangeAfterSale_DoesNotAlterSoldItem()
    {
        var water = Product(cost: 1000m, price: 2500m, stock: 10);
        var sale = Sale.Create(CashierId, Now, [new SaleLine(water, 1)], PaymentMethod.Cash, null);

        water.SetPrices(1500m, 3000m);

        sale.Items[0].UnitPrice.ShouldBe(2500m);
        sale.Items[0].UnitCost.ShouldBe(1000m);
        sale.Items[0].GrossProfit.ShouldBe(1500m);
    }

    [Fact]
    public void Void_RestoresStockAndRecordsWhoAndWhy()
    {
        var water = Product(stock: 10);
        var sale = Sale.Create(CashierId, Now, [new SaleLine(water, 4)], PaymentMethod.Cash, null);

        sale.Void(AdminId, "Cliente devolvió el producto", Now.AddMinutes(10));

        water.CurrentStock.ShouldBe(10);
        sale.Status.ShouldBe(SaleStatus.Voided);
        sale.VoidedByUserId.ShouldBe(AdminId);
        sale.VoidReason.ShouldBe("Cliente devolvió el producto");
        sale.StockMovements.ShouldContain(movement => movement.Type == MovementType.SaleVoid && movement.Quantity == 4);
    }

    [Fact]
    public void Void_Twice_Throws()
    {
        var sale = Sale.Create(CashierId, Now, [new SaleLine(Product(stock: 5), 1)], PaymentMethod.Cash, null);
        sale.Void(AdminId, "Error de digitación", Now);

        Should.Throw<DomainException>(() => sale.Void(AdminId, "Error de digitación", Now)).Code.ShouldBe("sale.already_voided");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ok ")]
    public void Void_WithoutMeaningfulReason_Throws(string reason)
    {
        var sale = Sale.Create(CashierId, Now, [new SaleLine(Product(stock: 5), 1)], PaymentMethod.Cash, null);

        Should.Throw<DomainException>(() => sale.Void(AdminId, reason, Now));
        sale.Status.ShouldBe(SaleStatus.Completed);
    }

    [Fact]
    public void VoidPolicy_AdminCanVoidAnyCompletedSale()
    {
        var sale = Sale.Create(CashierId, Now, [new SaleLine(Product(stock: 5), 1)], PaymentMethod.Cash, null);

        SaleVoidPolicy.CanVoid(sale, AdminId, UserRole.Admin, Now.AddDays(7), TimeSpan.FromMinutes(30)).ShouldBeTrue();
    }

    [Theory]
    [InlineData(CashierId, 29, true)]
    [InlineData(CashierId, 31, false)]
    [InlineData(99, 5, false)]
    public void VoidPolicy_CashierOnlyOwnSalesWithinWindow(int userId, int minutesLater, bool expected)
    {
        var sale = Sale.Create(CashierId, Now, [new SaleLine(Product(stock: 5), 1)], PaymentMethod.Cash, null);

        SaleVoidPolicy.CanVoid(sale, userId, UserRole.Cashier, Now.AddMinutes(minutesLater), TimeSpan.FromMinutes(30))
            .ShouldBe(expected);
    }

    [Fact]
    public void VoidPolicy_VoidedSaleCannotBeVoidedAgain()
    {
        var sale = Sale.Create(CashierId, Now, [new SaleLine(Product(stock: 5), 1)], PaymentMethod.Cash, null);
        sale.Void(AdminId, "Error de digitación", Now);

        SaleVoidPolicy.CanVoid(sale, AdminId, UserRole.Admin, Now, TimeSpan.FromMinutes(30)).ShouldBeFalse();
    }
}
