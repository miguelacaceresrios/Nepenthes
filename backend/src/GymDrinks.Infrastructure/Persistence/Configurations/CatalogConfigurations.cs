using GymDrinks.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GymDrinks.Infrastructure.Persistence.Configurations;

internal sealed class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.ToTable("Categories");
        builder.Property(category => category.Name).HasMaxLength(Category.NameMaxLength).IsRequired();
        builder.Property(category => category.Description).HasMaxLength(Category.DescriptionMaxLength);
        builder.HasIndex(category => category.Name).IsUnique();
    }
}

internal sealed class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.ToTable("Brands");
        builder.Property(brand => brand.Name).HasMaxLength(Brand.NameMaxLength).IsRequired();
        builder.HasIndex(brand => brand.Name).IsUnique();
    }
}

internal sealed class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ToTable("UnitsOfMeasure");
        builder.Property(unit => unit.Name).HasMaxLength(UnitOfMeasure.NameMaxLength).IsRequired();
        builder.Property(unit => unit.Abbreviation).HasMaxLength(UnitOfMeasure.AbbreviationMaxLength).IsRequired();
        builder.HasIndex(unit => unit.Name).IsUnique();
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products", table =>
        {
            table.HasCheckConstraint("CK_Products_CurrentStock", "[CurrentStock] >= 0");
            table.HasCheckConstraint("CK_Products_MinimumStock", "[MinimumStock] >= 0");
            table.HasCheckConstraint("CK_Products_Prices", "[CostPrice] >= 0 AND [SalePrice] >= 0");
        });

        builder.Property(product => product.Sku).HasMaxLength(Product.SkuMaxLength).IsRequired();
        builder.Property(product => product.Barcode).HasMaxLength(Product.BarcodeMaxLength);
        builder.Property(product => product.Name).HasMaxLength(Product.NameMaxLength).IsRequired();
        builder.Property(product => product.CostPrice).HasPrecision(18, Product.CostDecimals);
        builder.Ignore(product => product.IsLowStock);

        builder.HasOne(product => product.Category).WithMany().HasForeignKey(product => product.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(product => product.Brand).WithMany().HasForeignKey(product => product.BrandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(product => product.UnitOfMeasure).WithMany().HasForeignKey(product => product.UnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(product => product.Sku).IsUnique();
        builder.HasIndex(product => product.Barcode).IsUnique().HasFilter("[Barcode] IS NOT NULL");
        builder.HasIndex(product => product.Name);
    }
}
