using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Purchasing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Nepenthes.Infrastructure.Persistence.Configurations;

internal sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers");

        builder.Property(supplier => supplier.Name).HasMaxLength(Supplier.NameMaxLength).IsRequired();
        builder.Property(supplier => supplier.TaxId).HasMaxLength(Supplier.TaxIdMaxLength);
        builder.Property(supplier => supplier.ContactName).HasMaxLength(Supplier.ContactNameMaxLength);
        builder.Property(supplier => supplier.Phone).HasMaxLength(Supplier.PhoneMaxLength);
        builder.Property(supplier => supplier.Email).HasMaxLength(Supplier.EmailMaxLength);
        builder.Property(supplier => supplier.Address).HasMaxLength(Supplier.AddressMaxLength);
        builder.Property(supplier => supplier.Notes).HasMaxLength(Supplier.NotesMaxLength);

        builder.HasIndex(supplier => supplier.Name);
        builder.HasIndex(supplier => supplier.TaxId).IsUnique().HasFilter("[TaxId] IS NOT NULL");
    }
}

internal sealed class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.ToTable("Purchases", table =>
        {
            table.HasCheckConstraint("CK_Purchases_Total", "[Total] >= 0");
            table.HasCheckConstraint("CK_Purchases_VoidData", "[Status] <> 'Voided' OR ([VoidedAt] IS NOT NULL AND [VoidedByUserId] IS NOT NULL AND [VoidReason] IS NOT NULL)");
        });

        builder.Property(purchase => purchase.SupplierInvoiceNumber).HasMaxLength(Purchase.InvoiceNumberMaxLength);
        builder.Property(purchase => purchase.Notes).HasMaxLength(Purchase.NotesMaxLength);
        builder.Property(purchase => purchase.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(purchase => purchase.VoidReason).HasMaxLength(Purchase.VoidReasonMaxLength);

        builder.HasOne(purchase => purchase.Supplier).WithMany().HasForeignKey(purchase => purchase.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(purchase => purchase.RegisteredBy).WithMany().HasForeignKey(purchase => purchase.RegisteredByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(purchase => purchase.VoidedBy).WithMany().HasForeignKey(purchase => purchase.VoidedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(purchase => purchase.Items).WithOne().HasForeignKey(item => item.PurchaseId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(purchase => purchase.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(purchase => purchase.StockMovements).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(purchase => purchase.PurchaseDate);

        // Evita registrar dos veces la misma factura vigente de un proveedor.
        builder.HasIndex(purchase => new { purchase.SupplierId, purchase.SupplierInvoiceNumber })
            .IsUnique()
            .HasFilter("[SupplierInvoiceNumber] IS NOT NULL AND [Status] = 'Received'");
    }
}

internal sealed class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> builder)
    {
        builder.ToTable("PurchaseItems", table => table.HasCheckConstraint("CK_PurchaseItems_Quantity", "[Quantity] > 0"));

        builder.Property(item => item.UnitCost).HasPrecision(18, Product.CostDecimals);

        builder.HasOne(item => item.Product).WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}
