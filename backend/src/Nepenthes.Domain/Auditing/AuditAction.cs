namespace Nepenthes.Domain.Auditing;

public enum AuditAction
{
    SaleVoided = 1,
    PurchaseVoided = 2,
    ProductPriceChanged = 3,
    StockAdjusted = 4,
    WasteRecorded = 5,
    UserCreated = 6,
    UserUpdated = 7,
    UserRoleChanged = 8,
    UserActivated = 9,
    UserDeactivated = 10,
    PasswordReset = 11,
    LoginFailed = 12,
    UserLockedOut = 13,
    SettingsUpdated = 14,
    CashShiftClosed = 15,
    CashMovementRecorded = 16,
}
