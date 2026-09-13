using GymDrinks.Domain.Catalog;
using GymDrinks.Domain.Common;

namespace GymDrinks.Domain.Purchasing;

public sealed class PurchaseItem
{
    private PurchaseItem()
    {
    }

    internal PurchaseItem(Product product, int quantity, decimal unitCost)
    {
        Product = product;
        Quantity = Guard.Positive(quantity, "cantidad");
        UnitCost = Math.Round(Guard.NonNegative(unitCost, "costo unitario"), Product.CostDecimals);
        LineTotal = Math.Round(UnitCost * Quantity, Product.PriceDecimals);
    }

    public int Id { get; private set; }
    public int PurchaseId { get; private set; }
    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public int Quantity { get; private set; }
    public decimal UnitCost { get; private set; }
    public decimal LineTotal { get; private set; }
}
