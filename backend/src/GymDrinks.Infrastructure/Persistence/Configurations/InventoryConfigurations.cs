using GymDrinks.Domain.Catalog;
using GymDrinks.Domain.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymDrinks.Infrastructure.Persistence.Configurations;

internal sealed class InventoryMovementConfiguration : IEntityTypeConfiguration<InventoryMovement>
{
    public void Configure(EntityTypeBuilder<InventoryMovement> builder)
    {
        builder.ToTable("InventoryMovements", table =>
        {
            table.HasCheckConstraint("CK_InventoryMovements_Quantity", "[Quantity] <> 0");
            table.HasCheckConstraint("CK_InventoryMovements_StockAfter", "[StockAfter] >= 0");
        });

        builder.Property(movement => movement.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(movement => movement.UnitCost).HasPrecision(18, Product.CostDecimals);
        builder.Property(movement => movement.Reason).HasMaxLength(InventoryMovement.ReasonMaxLength);

        builder.HasOne(movement => movement.Product).WithMany().HasForeignKey(movement => movement.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(movement => movement.User).WithMany().HasForeignKey(movement => movement.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(movement => movement.Sale).WithMany(sale => sale.StockMovements).HasForeignKey(movement => movement.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(movement => movement.Purchase).WithMany(purchase => purchase.StockMovements).HasForeignKey(movement => movement.PurchaseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(movement => new { movement.ProductId, movement.OccurredAt });
        builder.HasIndex(movement => new { movement.Type, movement.OccurredAt });
        builder.HasIndex(movement => movement.OccurredAt);
    }
}

internal sealed class StockAlertConfiguration : IEntityTypeConfiguration<StockAlert>
{
    public void Configure(EntityTypeBuilder<StockAlert> builder)
    {
        builder.ToTable("StockAlerts");
        builder.Ignore(alert => alert.IsOpen);

        builder.HasOne(alert => alert.Product).WithMany().HasForeignKey(alert => alert.ProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(alert => alert.AcknowledgedBy).WithMany().HasForeignKey(alert => alert.AcknowledgedByUserId).OnDelete(DeleteBehavior.Restrict);

        // Como máximo una alerta abierta por producto.
        builder.HasIndex(alert => alert.ProductId).IsUnique().HasFilter("[ResolvedAt] IS NULL");
        builder.HasIndex(alert => alert.TriggeredAt);
    }
}
