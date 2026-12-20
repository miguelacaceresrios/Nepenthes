using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Sales;

namespace Nepenthes.Application.Common.Formatting;

/// <summary>Etiquetas en español para tickets y exportaciones.</summary>
public static class DisplayNames
{
    public static string For(PaymentMethod value) => value switch
    {
        PaymentMethod.Cash => "Efectivo",
        PaymentMethod.Transfer => "Transferencia",
        PaymentMethod.Card => "Tarjeta",
        _ => value.ToString(),
    };

    public static string For(MovementType value) => value switch
    {
        MovementType.PurchaseReceipt => "Entrada por compra",
        MovementType.Sale => "Salida por venta",
        MovementType.SaleVoid => "Reingreso por anulación de venta",
        MovementType.PurchaseVoid => "Salida por anulación de compra",
        MovementType.AdjustmentIn => "Ajuste de entrada",
        MovementType.AdjustmentOut => "Ajuste de salida",
        MovementType.Waste => "Merma",
        _ => value.ToString(),
    };
}
