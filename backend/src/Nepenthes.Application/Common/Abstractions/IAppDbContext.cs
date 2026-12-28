using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Identity;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Purchasing;
using Nepenthes.Domain.Sales;
using Nepenthes.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Nepenthes.Application.Common.Abstractions;

public interface IAppDbContext
{
    DbSet<Category> Categories { get; }
    DbSet<Brand> Brands { get; }
    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }
    DbSet<Product> Products { get; }
    DbSet<InventoryMovement> InventoryMovements { get; }
    DbSet<StockAlert> StockAlerts { get; }
    DbSet<Sale> Sales { get; }
    DbSet<SaleItem> SaleItems { get; }
    DbSet<CashShift> CashShifts { get; }
    DbSet<CashMovement> CashMovements { get; }
    DbSet<Supplier> Suppliers { get; }
    DbSet<Purchase> Purchases { get; }
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<BusinessSettings> BusinessSettings { get; }

    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
