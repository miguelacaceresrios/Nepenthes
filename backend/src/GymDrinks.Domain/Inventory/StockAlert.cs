using GymDrinks.Domain.Catalog;
using GymDrinks.Domain.Identity;

namespace GymDrinks.Domain.Inventory;

public sealed class StockAlert
{
    private StockAlert()
    {
    }

    public StockAlert(Product product, DateTime triggeredAt)
    {
        Product = product;
        StockAtTrigger = product.CurrentStock;
        MinimumStockAtTrigger = product.MinimumStock;
        TriggeredAt = triggeredAt;
    }

    public int Id { get; private set; }
    public int ProductId { get; private set; }
    public Product Product { get; private set; } = null!;
    public int StockAtTrigger { get; private set; }
    public int MinimumStockAtTrigger { get; private set; }
    public DateTime TriggeredAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public DateTime? AcknowledgedAt { get; private set; }
    public int? AcknowledgedByUserId { get; private set; }
    public User? AcknowledgedBy { get; private set; }

    public bool IsOpen => ResolvedAt is null;

    public void Resolve(DateTime resolvedAt) => ResolvedAt ??= resolvedAt;

    public void Acknowledge(int userId, DateTime acknowledgedAt)
    {
        if (AcknowledgedAt is not null)
        {
            return;
        }

        AcknowledgedByUserId = userId;
        AcknowledgedAt = acknowledgedAt;
    }
}
