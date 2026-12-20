using Nepenthes.Domain.Common;
using Nepenthes.Domain.Inventory;

namespace Nepenthes.Domain.Catalog;

public sealed class Product : IHasTimestamps
{
    public const int SkuMaxLength = 30;
    public const int BarcodeMaxLength = 50;
    public const int NameMaxLength = 120;
    public const int CostDecimals = 4;
    public const int PriceDecimals = 2;

    private Product()
    {
    }

    public Product(
        string sku,
        string? barcode,
        string name,
        int categoryId,
        int brandId,
        int unitOfMeasureId,
        decimal costPrice,
        decimal salePrice,
        int minimumStock)
    {
        UpdateDetails(sku, barcode, name, categoryId, brandId, unitOfMeasureId, minimumStock);
        SetPrices(costPrice, salePrice);
    }

    public int Id { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public string? Barcode { get; private set; }
    public string Name { get; private set; } = string.Empty;

    public int CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;
    public int BrandId { get; private set; }
    public Brand Brand { get; private set; } = null!;
    public int UnitOfMeasureId { get; private set; }
    public UnitOfMeasure UnitOfMeasure { get; private set; } = null!;

    /// <summary>Costo promedio ponderado; se recalcula con cada entrada de mercancía.</summary>
    public decimal CostPrice { get; private set; }
    public decimal SalePrice { get; private set; }
    public int CurrentStock { get; private set; }
    public int MinimumStock { get; private set; }
    public bool IsActive { get; private set; } = true;

    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public bool IsLowStock => CurrentStock <= MinimumStock;

    public void UpdateDetails(
        string sku,
        string? barcode,
        string name,
        int categoryId,
        int brandId,
        int unitOfMeasureId,
        int minimumStock)
    {
        Sku = Guard.Required(sku, "SKU", SkuMaxLength).ToUpperInvariant();
        Barcode = Guard.Optional(barcode, "código de barras", BarcodeMaxLength);
        Name = Guard.Required(name, "nombre", NameMaxLength);
        CategoryId = categoryId;
        BrandId = brandId;
        UnitOfMeasureId = unitOfMeasureId;
        MinimumStock = Guard.NonNegative(minimumStock, "stock mínimo");
    }

    public void SetPrices(decimal costPrice, decimal salePrice)
    {
        CostPrice = Math.Round(Guard.NonNegative(costPrice, "precio de compra"), CostDecimals);
        SalePrice = Math.Round(Guard.NonNegative(salePrice, "precio de venta"), PriceDecimals);
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    /// <summary>
    /// Registra una entrada de stock. El costo de las unidades entrantes se promedia con el del stock existente.
    /// </summary>
    public InventoryMovement IncreaseStock(
        MovementType type,
        int quantity,
        decimal unitCost,
        int userId,
        DateTime occurredAt,
        string? reason = null)
    {
        EnsureDirection(type, expectInbound: true);
        Guard.Positive(quantity, "cantidad");
        Guard.NonNegative(unitCost, "costo unitario");

        var stockBefore = CurrentStock;
        CostPrice = CalculateWeightedAverageCost(stockBefore, CostPrice, quantity, unitCost);
        CurrentStock = checked(stockBefore + quantity);

        return new InventoryMovement(this, type, quantity, stockBefore, CurrentStock, unitCost, userId, occurredAt, reason);
    }

    public InventoryMovement DecreaseStock(
        MovementType type,
        int quantity,
        int userId,
        DateTime occurredAt,
        string? reason = null) =>
        ApplyOutbound(type, quantity, CostPrice, userId, occurredAt, reason);

    /// <summary>
    /// Revierte la entrada de una compra anulada, deshaciendo su efecto sobre el costo promedio cuando es posible.
    /// </summary>
    public InventoryMovement ReversePurchaseReceipt(
        int quantity,
        decimal unitCost,
        int userId,
        DateTime occurredAt,
        string? reason)
    {
        var stockBefore = CurrentStock;
        var costBefore = CostPrice;
        var movement = ApplyOutbound(MovementType.PurchaseVoid, quantity, unitCost, userId, occurredAt, reason);

        if (CurrentStock > 0)
        {
            var remainingValue = stockBefore * costBefore - quantity * unitCost;
            if (remainingValue > 0)
            {
                CostPrice = Math.Round(remainingValue / CurrentStock, CostDecimals);
            }
        }

        return movement;
    }

    /// <summary>
    /// Ajusta el stock al valor contado físicamente. Devuelve null si no hay diferencia.
    /// </summary>
    public InventoryMovement? AdjustToCountedStock(int countedStock, int userId, DateTime occurredAt, string? reason)
    {
        Guard.NonNegative(countedStock, "stock contado");
        var difference = countedStock - CurrentStock;

        return difference switch
        {
            > 0 => IncreaseStock(MovementType.AdjustmentIn, difference, CostPrice, userId, occurredAt, reason),
            < 0 => DecreaseStock(MovementType.AdjustmentOut, -difference, userId, occurredAt, reason),
            _ => null,
        };
    }

    private InventoryMovement ApplyOutbound(
        MovementType type,
        int quantity,
        decimal unitCost,
        int userId,
        DateTime occurredAt,
        string? reason)
    {
        EnsureDirection(type, expectInbound: false);
        Guard.Positive(quantity, "cantidad");

        if (type == MovementType.Sale && !IsActive)
        {
            throw new DomainException("product.inactive", $"El producto '{Name}' está inactivo y no se puede vender.");
        }

        if (quantity > CurrentStock)
        {
            throw new DomainException(
                "inventory.insufficient_stock",
                $"Stock insuficiente para '{Name}': disponible {CurrentStock}, solicitado {quantity}.");
        }

        var stockBefore = CurrentStock;
        CurrentStock -= quantity;

        return new InventoryMovement(this, type, -quantity, stockBefore, CurrentStock, unitCost, userId, occurredAt, reason);
    }

    private static decimal CalculateWeightedAverageCost(int currentStock, decimal currentCost, int incomingQuantity, decimal incomingUnitCost)
    {
        if (currentStock <= 0)
        {
            return Math.Round(incomingUnitCost, CostDecimals);
        }

        var totalValue = currentStock * currentCost + incomingQuantity * incomingUnitCost;
        return Math.Round(totalValue / (currentStock + incomingQuantity), CostDecimals);
    }

    private static void EnsureDirection(MovementType type, bool expectInbound)
    {
        if (type.IsInbound() != expectInbound)
        {
            throw new ArgumentException($"El tipo de movimiento {type} no corresponde a una {(expectInbound ? "entrada" : "salida")}.", nameof(type));
        }
    }
}
