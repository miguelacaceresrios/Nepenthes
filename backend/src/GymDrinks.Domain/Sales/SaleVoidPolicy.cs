using GymDrinks.Domain.Identity;

namespace GymDrinks.Domain.Sales;

public static class SaleVoidPolicy
{
    /// <summary>
    /// El administrador puede anular cualquier venta completada; el cajero solo las suyas y dentro de la ventana configurada.
    /// </summary>
    public static bool CanVoid(Sale sale, int userId, UserRole role, DateTime now, TimeSpan cashierWindow) =>
        CanVoid(sale.Status, sale.CashierId, sale.SoldAt, userId, role, now, cashierWindow);

    public static bool CanVoid(
        SaleStatus status,
        int cashierId,
        DateTime soldAt,
        int userId,
        UserRole role,
        DateTime now,
        TimeSpan cashierWindow)
    {
        if (status != SaleStatus.Completed)
        {
            return false;
        }

        return role == UserRole.Admin
            || (cashierId == userId && now - soldAt <= cashierWindow);
    }
}
