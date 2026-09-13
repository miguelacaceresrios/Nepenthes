using GymDrinks.Domain.Catalog;

namespace GymDrinks.Domain.Sales;

/// <summary>
/// Línea de venta con nombre, precio y costo congelados al momento de vender,
/// para que la ganancia histórica no cambie si luego se editan los productos.
/// </summary>
public sealed class SaleItem
{
    private SaleItem()
    {
    }

    internal SaleItem(Product product, int quantity)
    {
        Product = product;
        ProductName = product.Name;
        Quantity = quantity;
        UnitPrice = product.SalePrice;
        UnitCost = product.CostPrice;
        LineTotal = product.SalePrice * quantity;
    }

    public int Id { get; private set; }
    public int SaleId { get; private set; }
    public Sale Sale { get; private set; } = null!;
    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public string ProductName { get; private set; } = string.Empty;
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }

    public decimal GrossProfit => (UnitPrice - UnitCost) * Quantity;
}
