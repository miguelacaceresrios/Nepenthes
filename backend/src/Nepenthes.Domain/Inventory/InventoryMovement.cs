using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;

namespace Nepenthes.Domain.Inventory;

/// <summary>
/// Registro inmutable de un cambio de stock. Es la fuente de verdad del inventario:
/// <see cref="StockBefore"/> y <see cref="StockAfter"/> permiten reconstruir el stock en cualquier fecha.
/// </summary>
public sealed class InventoryMovement
{
    public const int ReasonMaxLength = 250;

    private InventoryMovement()
    {
    }

    internal InventoryMovement(
        Product product,
        MovementType type,
        int quantity,
        int stockBefore,
        int stockAfter,
        decimal unitCost,
        int userId,
        DateTime occurredAt,
        string? reason)
    {
        Product = product;
        Type = type;
        Quantity = quantity;
        StockBefore = stockBefore;
        StockAfter = stockAfter;
        UnitCost = unitCost;
        UserId = userId;
        OccurredAt = occurredAt;
        Reason = Guard.Optional(reason, "motivo", ReasonMaxLength);
    }

    public long Id { get; private set; }
    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public MovementType Type { get; private set; }

    /// <summary>Positiva en entradas, negativa en salidas.</summary>
    public int Quantity { get; private set; }
    public int StockBefore { get; private set; }
    public int StockAfter { get; private set; }
    public decimal UnitCost { get; private set; }
    public string? Reason { get; private set; }

    public int? SaleId { get; private set; }
    public Sale? Sale { get; private set; }
    public int? PurchaseId { get; private set; }
    public Purchase? Purchase { get; private set; }

    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public DateTime OccurredAt { get; private set; }
}
