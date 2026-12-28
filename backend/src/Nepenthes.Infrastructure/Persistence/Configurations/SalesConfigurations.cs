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
