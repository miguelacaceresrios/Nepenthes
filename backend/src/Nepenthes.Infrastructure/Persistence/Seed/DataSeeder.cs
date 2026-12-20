using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Common.Validation;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;
using Nepenthes.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Nepenthes.Infrastructure.Persistence.Seed;

/// <summary>
/// Datos iniciales idempotentes: configuración del negocio, administrador y, opcionalmente,
/// catálogo de ejemplo y actividad de demostración. Nunca modifica datos existentes.
/// </summary>
public sealed class DataSeeder(
    AppDbContext db,
    IPasswordHasher passwordHasher,
    StockAlertEvaluator stockAlertEvaluator,
    IOptions<SeedOptions> options,
    TimeProvider timeProvider,
    ILogger<DataSeeder> logger)
{
    private const int DemoDays = 30;

    private SeedOptions Settings => options.Value;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var businessSettings = await SeedBusinessSettingsAsync(cancellationToken);
        var admin = await SeedAdminAsync(cancellationToken);

        var catalogIsEmpty = !await db.Products.AnyAsync(cancellationToken) && !await db.Categories.AnyAsync(cancellationToken);
        if (!Settings.SampleCatalog || !catalogIsEmpty)
        {
            return;
        }

        var catalog = await SeedCatalogAsync(cancellationToken);
        var suppliers = await SeedSuppliersAsync(cancellationToken);

        if (Settings.DemoActivity)
        {
            await SeedDemoActivityAsync(admin, catalog, suppliers, businessSettings, cancellationToken);
        }
        else
        {
            await SeedInitialStockAsync(admin, catalog, cancellationToken);
        }

        await stockAlertEvaluator.EvaluateAsync(catalog.Select(item => item.Product), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Catálogo de ejemplo creado con {ProductCount} productos.", catalog.Count);
    }

    private async Task<BusinessSettings> SeedBusinessSettingsAsync(CancellationToken cancellationToken)
    {
        var existing = await db.BusinessSettings.FirstOrDefaultAsync(item => item.Id == BusinessSettings.SingletonId, cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var settings = new BusinessSettings(
            new BusinessSettingsDetails(
                Settings.BusinessName,
                TaxId: null,
                Address: null,
                Phone: null,
                Settings.CurrencyCode,
                Settings.TimeZoneId,
                "¡Gracias por tu compra! Hidrátate bien."),
            timeProvider.GetUtcDateTime());

        db.BusinessSettings.Add(settings);
        await db.SaveChangesAsync(cancellationToken);
        return settings;
    }

    private async Task<User> SeedAdminAsync(CancellationToken cancellationToken)
    {
        var existingAdmin = await db.Users
            .Where(user => user.Role == UserRole.Admin)
            .OrderBy(user => user.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingAdmin is not null)
        {
            return existingAdmin;
        }

        EnsureAcceptablePassword(Settings.AdminPassword, "Seed:AdminPassword");

        var admin = new User(Settings.AdminFullName, Settings.AdminUsername, passwordHasher.Hash(Settings.AdminPassword!), UserRole.Admin);
        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Administrador '{Username}' creado; deberá cambiar la contraseña en su primer inicio de sesión.",
            admin.Username);
        return admin;
    }

    private async Task<List<(Product Product, SampleProduct Sample)>> SeedCatalogAsync(CancellationToken cancellationToken)
    {
        var categories = SampleCatalog.Categories.ToDictionary(item => item.Name, item => new Category(item.Name, item.Description));
        var brands = SampleCatalog.Brands.ToDictionary(name => name, name => new Brand(name));
        var units = SampleCatalog.Units.ToDictionary(item => item.Name, item => new UnitOfMeasure(item.Name, item.Abbreviation));

        db.Categories.AddRange(categories.Values);
        db.Brands.AddRange(brands.Values);
        db.UnitsOfMeasure.AddRange(units.Values);
        await db.SaveChangesAsync(cancellationToken);

        var catalog = SampleCatalog.Products
            .Select(sample => (
                Product: new Product(
                    sample.Sku,
                    sample.Barcode,
                    sample.Name,
                    categories[sample.Category].Id,
                    brands[sample.Brand].Id,
                    units[sample.Unit].Id,
                    sample.Cost,
                    sample.Price,
                    sample.MinimumStock),
                Sample: sample))
            .ToList();

        db.Products.AddRange(catalog.Select(item => item.Product));
        await db.SaveChangesAsync(cancellationToken);
        return catalog;
    }

    private async Task<List<Supplier>> SeedSuppliersAsync(CancellationToken cancellationToken)
    {
        var suppliers = SampleCatalog.Suppliers
            .Select(item => new Supplier(new SupplierDetails(item.Name, item.TaxId, item.Contact, item.Phone, item.Email, item.Address, Notes: null)))
            .ToList();

        db.Suppliers.AddRange(suppliers);
        await db.SaveChangesAsync(cancellationToken);
        return suppliers;
    }

    private async Task SeedInitialStockAsync(User admin, List<(Product Product, SampleProduct Sample)> catalog, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcDateTime();
        foreach (var (product, sample) in catalog)
        {
            db.InventoryMovements.Add(product.IncreaseStock(MovementType.AdjustmentIn, sample.InitialStock, product.CostPrice, admin.Id, now, "Stock inicial"));
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Simula un mes de operación: dos compras, ventas diarias en horario del gimnasio, una merma y una anulación.
    /// Usa una semilla fija para que los datos sean reproducibles.
    /// </summary>
    private async Task SeedDemoActivityAsync(
        User admin,
        List<(Product Product, SampleProduct Sample)> catalog,
        List<Supplier> suppliers,
        BusinessSettings businessSettings,
        CancellationToken cancellationToken)
    {
        var cashier = await SeedDemoCashierAsync(cancellationToken);
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(businessSettings.TimeZoneId);
        var random = new Random(2026);
        var today = BusinessCalendar.ToLocalDate(timeProvider.GetUtcDateTime(), timeZone);

        RegisterDemoPurchase(suppliers[0], "FAC-1001", today.AddDays(-DemoDays - 1), catalog, multiplier: 2, admin, timeZone);
        await db.SaveChangesAsync(cancellationToken);

        Sale? saleToVoid = null;

        for (var daysAgo = DemoDays; daysAgo >= 1; daysAgo--)
        {
            var date = today.AddDays(-daysAgo);

            if (daysAgo == DemoDays / 2)
            {
                RegisterDemoPurchase(suppliers[1], "BX-2044", date, catalog, multiplier: 1, admin, timeZone);
            }

            var saleTimes = Enumerable.Range(0, random.Next(8, 16))
                .Select(_ => LocalToUtc(date, random.Next(6 * 60, 21 * 60), timeZone))
                .Order()
                .ToList();

            foreach (var soldAt in saleTimes)
            {
                var lines = PickSaleLines(random, catalog);
                if (lines.Count == 0)
                {
                    continue;
                }

                var sale = Sale.Create(cashier.Id, soldAt, lines, PickPaymentMethod(random), amountReceived: null);
                db.Sales.Add(sale);
                saleToVoid = daysAgo == 3 ? sale : saleToVoid;
            }

            if (daysAgo == 12 && catalog.FirstOrDefault(item => item.Product.CurrentStock > 0).Product is { } damaged)
            {
                db.InventoryMovements.Add(damaged.DecreaseStock(
                    MovementType.Waste,
                    1,
                    admin.Id,
                    LocalToUtc(date, 20 * 60, timeZone),
                    "Envase dañado en la nevera"));
            }

            await db.SaveChangesAsync(cancellationToken);

            if (daysAgo == 3 && saleToVoid is not null)
            {
                saleToVoid.Void(admin.Id, "Venta registrada dos veces por error", saleToVoid.SoldAt.AddMinutes(5));
                await db.SaveChangesAsync(cancellationToken);
            }
        }
    }

    private async Task<User> SeedDemoCashierAsync(CancellationToken cancellationToken)
    {
        var username = User.NormalizeUsername(Settings.DemoCashierUsername);
        var cashier = await db.Users.FirstOrDefaultAsync(user => user.Username == username, cancellationToken);
        if (cashier is not null)
        {
            return cashier;
        }

        EnsureAcceptablePassword(Settings.DemoCashierPassword, "Seed:DemoCashierPassword");

        cashier = new User("Cajero de prueba", username, passwordHasher.Hash(Settings.DemoCashierPassword!), UserRole.Cashier);
        db.Users.Add(cashier);
        await db.SaveChangesAsync(cancellationToken);
        return cashier;
    }

    private void RegisterDemoPurchase(
        Supplier supplier,
        string invoiceNumber,
        DateOnly date,
        List<(Product Product, SampleProduct Sample)> catalog,
        int multiplier,
        User admin,
        TimeZoneInfo timeZone)
    {
        var lines = catalog
            .Select(item => new PurchaseLine(item.Product, item.Sample.InitialStock * multiplier, item.Sample.Cost))
            .ToList();

        var purchase = Purchase.Register(supplier, invoiceNumber, date, "Compra de demostración", lines, admin.Id, LocalToUtc(date, 7 * 60, timeZone));
        db.Purchases.Add(purchase);
    }

    private static List<SaleLine> PickSaleLines(Random random, List<(Product Product, SampleProduct Sample)> catalog)
    {
        var lines = new List<SaleLine>();
        var lineCount = random.Next(1, 4);

        for (var attempt = 0; attempt < lineCount * 3 && lines.Count < lineCount; attempt++)
        {
            var available = catalog
                .Where(item => item.Product.CurrentStock > 0 && lines.All(line => line.Product != item.Product))
                .ToList();

            if (available.Count == 0)
            {
                break;
            }

            var product = PickWeighted(random, available);
            lines.Add(new SaleLine(product, Math.Min(random.Next(1, 3), product.CurrentStock)));
        }

        return lines;
    }

    private static Product PickWeighted(Random random, List<(Product Product, SampleProduct Sample)> candidates)
    {
        var target = random.Next(candidates.Sum(item => item.Sample.Popularity));
        foreach (var (product, sample) in candidates)
        {
            target -= sample.Popularity;
            if (target < 0)
            {
                return product;
            }
        }

        return candidates[^1].Product;
    }

    private static PaymentMethod PickPaymentMethod(Random random) => random.Next(100) switch
    {
        < 55 => PaymentMethod.Cash,
        < 80 => PaymentMethod.Transfer,
        _ => PaymentMethod.Card,
    };

    private static DateTime LocalToUtc(DateOnly date, int minuteOfDay, TimeZoneInfo timeZone) =>
        BusinessCalendar.StartOfDayUtc(date, timeZone).AddMinutes(minuteOfDay);

    private static void EnsureAcceptablePassword(string? password, string settingName)
    {
        var isAcceptable = password is { Length: >= ValidationRules.PasswordMinLength and <= ValidationRules.PasswordMaxLength }
            && password.Any(char.IsLetter)
            && password.Any(char.IsDigit);

        if (!isAcceptable)
        {
            throw new InvalidOperationException(
                $"Configura '{settingName}' con una contraseña de {ValidationRules.PasswordMinLength} a {ValidationRules.PasswordMaxLength} caracteres que incluya letras y números.");
        }
    }
}
