using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;

namespace Nepenthes.Domain.Tests;

internal static class TestData
{
    public const int AdminId = 1;
    public const int CashierId = 2;

    public static readonly DateTime Now = new(2026, 3, 10, 15, 0, 0, DateTimeKind.Utc);

    public static Product Product(string name = "Agua 600 ml", decimal cost = 1000m, decimal price = 2500m, int stock = 0, int minimumStock = 5)
    {
        var product = new Product($"SKU-{Guid.NewGuid():N}"[..20], barcode: null, name, 1, 1, 1, cost, price, minimumStock);
        if (stock > 0)
        {
            product.IncreaseStock(MovementType.AdjustmentIn, stock, cost, AdminId, Now.AddDays(-1), "Stock inicial");
        }

        return product;
    }

    public static Supplier Supplier() =>
        new(new SupplierDetails("Distribuidora de prueba", "900000000-1", null, null, null, null, null));
}
