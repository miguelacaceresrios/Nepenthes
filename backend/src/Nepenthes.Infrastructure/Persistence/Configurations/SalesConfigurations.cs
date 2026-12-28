using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nepenthes.Infrastructure.Persistence.Configurations;

internal sealed class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.ToTable("Sales", table =>
        {
            table.HasCheckConstraint("CK_Sales_Total", "[Total] >= 0");
            table.HasCheckConstraint("CK_Sales_VoidData", "[Status] <> 'Voided' OR ([VoidedAt] IS NOT NULL AND [VoidedByUserId] IS NOT NULL AND [VoidReason] IS NOT NULL)");
        });

        builder.Ignore(sale => sale.Number);
        builder.Property(sale => sale.PaymentMethod).HasConversion<string>().HasMaxLength(20);
        builder.Property(sale => sale.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(sale => sale.VoidReason).HasMaxLength(Sale.VoidReasonMaxLength);

        builder.HasOne(sale => sale.Cashier).WithMany().HasForeignKey(sale => sale.CashierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(sale => sale.VoidedBy).WithMany().HasForeignKey(sale => sale.VoidedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(sale => sale.ReplacesSale).WithMany().HasForeignKey(sale => sale.ReplacesSaleId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(sale => sale.CashShift).WithMany().HasForeignKey(sale => sale.CashShiftId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(sale => sale.Items).WithOne(item => item.Sale).HasForeignKey(item => item.SaleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(sale => sale.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(sale => sale.StockMovements).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(sale => sale.SoldAt);
        builder.HasIndex(sale => new { sale.CashierId, sale.SoldAt });
        builder.HasIndex(sale => new { sale.Status, sale.SoldAt });
        builder.HasIndex(sale => sale.ReplacesSaleId).IsUnique().HasFilter("[ReplacesSaleId] IS NOT NULL");
        builder.HasIndex(sale => sale.RequestId).IsUnique().HasFilter("[RequestId] IS NOT NULL");
    }
}

internal sealed class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.ToTable("SaleItems", table => table.HasCheckConstraint("CK_SaleItems_Quantity", "[Quantity] > 0"));

        builder.Property(item => item.ProductName).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(item => item.UnitCost).HasPrecision(18, Product.CostDecimals);

        builder.HasOne(item => item.Product).WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CashShiftConfiguration : IEntityTypeConfiguration<CashShift>
{
    public void Configure(EntityTypeBuilder<CashShift> builder)
    {
        builder.ToTable("CashShifts", table =>
        {
            table.HasCheckConstraint("CK_CashShifts_Amounts", "[OpeningAmount] >= 0 AND [ExpectedAmount] >= 0 AND [SalesCount] >= 0");
            table.HasCheckConstraint("CK_CashShifts_CloseData", "[ClosedAt] IS NULL OR ([ClosedByUserId] IS NOT NULL AND [CountedAmount] IS NOT NULL)");
        });

        builder.Property(shift => shift.Note).HasMaxLength(CashShift.NoteMaxLength);

        builder.HasOne(shift => shift.Cashier).WithMany().HasForeignKey(shift => shift.CashierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(shift => shift.ClosedBy).WithMany().HasForeignKey(shift => shift.ClosedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(shift => shift.Movements).WithOne(movement => movement.CashShift).HasForeignKey(movement => movement.CashShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(shift => shift.Movements).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Un cajero no puede tener dos turnos abiertos, ni siquiera si los abre desde dos equipos a la vez.
        builder.HasIndex(shift => shift.CashierId).IsUnique().HasFilter("[ClosedAt] IS NULL");
        builder.HasIndex(shift => new { shift.CashierId, shift.OpenedAt });
        builder.HasIndex(shift => shift.OpenedAt);
    }
}

internal sealed class CashMovementConfiguration : IEntityTypeConfiguration<CashMovement>
{
    public void Configure(EntityTypeBuilder<CashMovement> builder)
    {
        builder.ToTable("CashMovements", table => table.HasCheckConstraint("CK_CashMovements_Amount", "[Amount] > 0"));

        builder.Property(movement => movement.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(movement => movement.Reason).HasMaxLength(CashMovement.ReasonMaxLength).IsRequired();

        builder.HasOne(movement => movement.Sale).WithMany().HasForeignKey(movement => movement.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(movement => movement.User).WithMany().HasForeignKey(movement => movement.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
