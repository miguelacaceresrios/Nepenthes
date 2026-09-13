using GymDrinks.Domain.Auditing;
using GymDrinks.Domain.Identity;
using GymDrinks.Domain.Inventory;
using GymDrinks.Domain.Purchasing;
using GymDrinks.Domain.Sales;

namespace GymDrinks.Application.Common.Formatting;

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

    public static string For(SaleStatus value) => value switch
    {
        SaleStatus.Completed => "Completada",
        SaleStatus.Voided => "Anulada",
        _ => value.ToString(),
    };

    public static string For(PurchaseStatus value) => value switch
    {
        PurchaseStatus.Received => "Recibida",
        PurchaseStatus.Voided => "Anulada",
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

    public static string For(UserRole value) => value switch
    {
        UserRole.Admin => "Administrador",
        UserRole.Cashier => "Cajero",
        _ => value.ToString(),
    };

    public static string For(AuditAction value) => value switch
    {
        AuditAction.SaleVoided => "Venta anulada",
        AuditAction.PurchaseVoided => "Compra anulada",
        AuditAction.ProductPriceChanged => "Precio modificado",
        AuditAction.StockAdjusted => "Ajuste de stock",
        AuditAction.WasteRecorded => "Merma registrada",
        AuditAction.UserCreated => "Usuario creado",
        AuditAction.UserUpdated => "Usuario modificado",
        AuditAction.UserRoleChanged => "Rol modificado",
        AuditAction.UserActivated => "Usuario activado",
        AuditAction.UserDeactivated => "Usuario desactivado",
        AuditAction.PasswordReset => "Contraseña restablecida",
        AuditAction.LoginFailed => "Inicio de sesión fallido",
        AuditAction.UserLockedOut => "Cuenta bloqueada",
        AuditAction.SettingsUpdated => "Configuración modificada",
        _ => value.ToString(),
    };
}
