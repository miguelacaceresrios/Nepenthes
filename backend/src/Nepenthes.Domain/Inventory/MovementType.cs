namespace Nepenthes.Domain.Inventory;

public enum MovementType
{
    PurchaseReceipt = 1,
    Sale = 2,
    SaleVoid = 3,
    PurchaseVoid = 4,
    AdjustmentIn = 5,
    AdjustmentOut = 6,
    Waste = 7,
}

public static class MovementTypeExtensions
{
    public static bool IsInbound(this MovementType type) =>
        type is MovementType.PurchaseReceipt or MovementType.SaleVoid or MovementType.AdjustmentIn;
}
