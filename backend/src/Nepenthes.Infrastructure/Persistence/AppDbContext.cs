using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Common;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;
using Nepenthes.Domain.Settings;
using Nepenthes.Infrastructure.Persistence.Conventions;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options, TimeProvider timeProvider)
    : DbContext(options), IAppDbContext
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<StockAlert> StockAlerts => Set<StockAlert>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<CashShift> CashShifts => Set<CashShift>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BusinessSettings> BusinessSettings => Set<BusinessSettings>();

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        StampTimestamps();
        return base.SaveChanges();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // rowversion es exclusivo de SQL Server; en SQLite (tests) la concurrencia optimista no aplica.
        if (Database.IsSqlServer())
        {
            modelBuilder.Entity<Product>().Property(product => product.RowVersion).IsRowVersion();
            modelBuilder.Entity<Sale>().Property(sale => sale.RowVersion).IsRowVersion();
            modelBuilder.Entity<CashShift>().Property(shift => shift.RowVersion).IsRowVersion();
            modelBuilder.Entity<Purchase>().Property(purchase => purchase.RowVersion).IsRowVersion();
        }
        else
        {
            modelBuilder.Entity<Product>().Ignore(product => product.RowVersion);
            modelBuilder.Entity<Sale>().Ignore(sale => sale.RowVersion);
            modelBuilder.Entity<CashShift>().Ignore(shift => shift.RowVersion);
            modelBuilder.Entity<Purchase>().Ignore(purchase => purchase.RowVersion);
        }
    }

    private void StampTimestamps()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var entry in ChangeTracker.Entries<IHasTimestamps>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(nameof(IHasTimestamps.CreatedAt)).CurrentValue = now;
                entry.Property(nameof(IHasTimestamps.UpdatedAt)).CurrentValue = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(nameof(IHasTimestamps.UpdatedAt)).CurrentValue = now;
            }
        }
    }
}
