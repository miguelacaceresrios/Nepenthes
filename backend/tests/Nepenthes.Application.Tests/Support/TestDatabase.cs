using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Options;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Application.Purchasing.Purchases;
using Nepenthes.Application.Reports;
using Nepenthes.Application.Reports.Export;
using Nepenthes.Application.Sales;
using Nepenthes.Application.Sales.CashShifts;
using Nepenthes.Application.Sales.Tickets;
using Nepenthes.Application.Common.Contracts;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;
using Nepenthes.Domain.Settings;
using Nepenthes.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;

namespace Nepenthes.Application.Tests.Support;

/// <summary>
/// Base SQLite en memoria con el modelo real de EF Core, un catálogo mínimo, y un administrador y un cajero
/// que ya abrieron su turno de caja con <see cref="OpeningAmount"/>.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    public static readonly DateTimeOffset StartTime = new(2026, 3, 10, 15, 0, 0, TimeSpan.Zero);

    public const decimal OpeningAmount = 50_000m;

    private readonly SqliteConnection _connection;

    private TestDatabase(SqliteConnection connection)
    {
        _connection = connection;
        Context = CreateContext();
    }

    public FakeTimeProvider Time { get; } = new(StartTime);
    public FakeCurrentUser CurrentUser { get; } = new();
    public AppDbContext Context { get; }
    public int AdminId { get; private set; }
    public int CashierId { get; private set; }
    public int CategoryId { get; private set; }
    public int BrandId { get; private set; }
    public int UnitId { get; private set; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var database = new TestDatabase(connection);
        await database.Context.Database.EnsureCreatedAsync();
        await database.SeedAsync();
        return database;
    }

    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options, Time);

    public void SignInAsAdmin() => CurrentUser.Set(AdminId, UserRole.Admin);

    public void SignInAsCashier() => CurrentUser.Set(CashierId, UserRole.Cashier);

    public async Task<Product> AddProductAsync(string sku, decimal cost, decimal price, int stock, int minimumStock)
    {
        var product = new Product(sku, null, $"Producto {sku}", CategoryId, BrandId, UnitId, cost, price, minimumStock);
        Context.Products.Add(product);
        if (stock > 0)
        {
            Context.InventoryMovements.Add(product.IncreaseStock(MovementType.AdjustmentIn, stock, cost, AdminId, Time.GetUtcNow().UtcDateTime, "Stock inicial"));
        }

        await Context.SaveChangesAsync();
        return product;
    }

    public async Task<Supplier> AddSupplierAsync(string name = "Distribuidora de prueba")
    {
        var supplier = new Supplier(new SupplierDetails(name, null, null, null, null, null, null));
        Context.Suppliers.Add(supplier);
        await Context.SaveChangesAsync();
        return supplier;
    }

    public SaleService CreateSaleService(int cashierVoidWindowMinutes = 30) => new(
        Context,
        CurrentUser,
        CreateAuditLogger(),
        new StockAlertEvaluator(Context, Time),
        CreateCalendar(),
        new NullTicketGenerator(),
        Microsoft.Extensions.Options.Options.Create(new SalesOptions { CashierVoidWindowMinutes = cashierVoidWindowMinutes }),
        Time);

    public CashShiftService CreateCashShiftService() =>
        new(Context, CurrentUser, CreateAuditLogger(), CreateCalendar(), Time);

    public PurchaseService CreatePurchaseService() =>
        new(Context, CurrentUser, CreateAuditLogger(), new StockAlertEvaluator(Context, Time), Time);

    public ReportService CreateReportService() =>
        new(Context, CreateCalendar(), new NullReportExporter(), Time);

    public async ValueTask DisposeAsync()
    {
        await Context.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private IAuditLogger CreateAuditLogger() => new AuditLogger(Context, CurrentUser, Time);

    private BusinessCalendar CreateCalendar() => new(Context, new MemoryCache(new MemoryCacheOptions()), Time);

    private async Task SeedAsync()
    {
        var admin = new User("Admin", "admin", "hash", UserRole.Admin);
        var cashier = new User("Cajero", "cajero", "hash", UserRole.Cashier);
        var category = new Category("Hidratantes", null);
        var brand = new Brand("Marca");
        var unit = new UnitOfMeasure("Botella", "bot");

        Context.AddRange(admin, cashier, category, brand, unit);
        Context.BusinessSettings.Add(new BusinessSettings(
            new BusinessSettingsDetails("Gym de prueba", null, null, null, "COP", "America/Bogota", null),
            Time.GetUtcNow().UtcDateTime));
        await Context.SaveChangesAsync();

        Context.CashShifts.AddRange(
            CashShift.Open(admin.Id, OpeningAmount, Time.GetUtcNow().UtcDateTime),
            CashShift.Open(cashier.Id, OpeningAmount, Time.GetUtcNow().UtcDateTime));
        await Context.SaveChangesAsync();

        AdminId = admin.Id;
        CashierId = cashier.Id;
        CategoryId = category.Id;
        BrandId = brand.Id;
        UnitId = unit.Id;
        SignInAsAdmin();
    }

    private sealed class NullTicketGenerator : ITicketPdfGenerator
    {
        public byte[] Generate(TicketDocument ticket) => [];
    }

    private sealed class NullReportExporter : IReportExporter
    {
        public GeneratedFile Export(ReportDocument document, ExportFormat format) => new([], "application/octet-stream", "report");
    }
}

public sealed class FakeCurrentUser : ICurrentUser
{
    public int? UserId { get; private set; }
    public UserRole? Role { get; private set; }
    public string? IpAddress => "127.0.0.1";

    public void Set(int userId, UserRole role)
    {
        UserId = userId;
        Role = role;
    }
}
