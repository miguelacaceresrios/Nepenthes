using GymDrinks.Domain.Common;
using GymDrinks.Domain.Inventory;
using static GymDrinks.Domain.Tests.TestData;

namespace GymDrinks.Domain.Tests;

public sealed class ProductStockTests
{
    [Fact]
    public void DecreaseStock_ReducesStockAndRecordsNegativeMovement()
    {
        var product = Product(stock: 10);

        var movement = product.DecreaseStock(MovementType.Sale, 3, CashierId, Now);

        product.CurrentStock.ShouldBe(7);
        movement.Quantity.ShouldBe(-3);
        movement.StockBefore.ShouldBe(10);
        movement.StockAfter.ShouldBe(7);
        movement.UnitCost.ShouldBe(product.CostPrice);
    }

    [Fact]
    public void DecreaseStock_MoreThanAvailable_ThrowsAndKeepsStock()
    {
        var product = Product(stock: 2);

        var exception = Should.Throw<DomainException>(() => product.DecreaseStock(MovementType.Sale, 3, CashierId, Now));

        exception.Code.ShouldBe("inventory.insufficient_stock");
        product.CurrentStock.ShouldBe(2);
    }

    [Fact]
    public void DecreaseStock_ForSaleOfInactiveProduct_Throws()
    {
        var product = Product(stock: 5);
        product.SetActive(false);

        Should.Throw<DomainException>(() => product.DecreaseStock(MovementType.Sale, 1, CashierId, Now))
            .Code.ShouldBe("product.inactive");
    }

    [Fact]
    public void IncreaseStock_RecalculatesWeightedAverageCost()
    {
        var product = Product(cost: 1000m, stock: 10);

        product.IncreaseStock(MovementType.PurchaseReceipt, 30, 2000m, AdminId, Now);

        product.CurrentStock.ShouldBe(40);
        product.CostPrice.ShouldBe(1750m);
    }

    [Fact]
    public void IncreaseStock_WithoutPreviousStock_UsesIncomingCost()
    {
        var product = Product(cost: 1000m);

        product.IncreaseStock(MovementType.PurchaseReceipt, 12, 1300m, AdminId, Now);

        product.CostPrice.ShouldBe(1300m);
    }

    [Fact]
    public void IncreaseStock_WithOutboundMovementType_IsRejected()
    {
        var product = Product();

        Should.Throw<ArgumentException>(() => product.IncreaseStock(MovementType.Sale, 1, 1000m, AdminId, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-4)]
    public void StockChanges_WithNonPositiveQuantity_AreRejected(int quantity)
    {
        var product = Product(stock: 10);

        Should.Throw<DomainException>(() => product.DecreaseStock(MovementType.Waste, quantity, AdminId, Now));
    }

    [Fact]
    public void AdjustToCountedStock_RecordsOnlyTheDifference()
    {
        var product = Product(stock: 10);

        var shortage = product.AdjustToCountedStock(8, AdminId, Now, "Conteo semanal");
        var noChange = product.AdjustToCountedStock(8, AdminId, Now, "Conteo semanal");

        shortage.ShouldNotBeNull();
        shortage.Type.ShouldBe(MovementType.AdjustmentOut);
        shortage.Quantity.ShouldBe(-2);
        noChange.ShouldBeNull();
        product.CurrentStock.ShouldBe(8);
    }

    [Fact]
    public void ReversePurchaseReceipt_RestoresPreviousAverageCost()
    {
        var product = Product(cost: 1000m, stock: 10);
        product.IncreaseStock(MovementType.PurchaseReceipt, 10, 2000m, AdminId, Now);

        product.ReversePurchaseReceipt(10, 2000m, AdminId, Now, "Compra anulada");

        product.CurrentStock.ShouldBe(10);
        product.CostPrice.ShouldBe(1000m);
    }

    [Theory]
    [InlineData(5, 5, true)]
    [InlineData(4, 5, true)]
    [InlineData(6, 5, false)]
    public void IsLowStock_WhenStockAtOrBelowMinimum(int stock, int minimum, bool expected)
    {
        var product = Product(stock: stock, minimumStock: minimum);

        product.IsLowStock.ShouldBe(expected);
    }
}
