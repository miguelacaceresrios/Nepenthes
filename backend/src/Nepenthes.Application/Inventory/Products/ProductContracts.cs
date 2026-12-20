using FluentValidation;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Domain.Catalog;

namespace Nepenthes.Application.Inventory.Products;

public sealed record ProductDto(
    int Id,
    string Sku,
    string? Barcode,
    string Name,
    int CategoryId,
    string CategoryName,
    int BrandId,
    string BrandName,
    int UnitOfMeasureId,
    string UnitOfMeasureAbbreviation,
    decimal CostPrice,
    decimal SalePrice,
    int CurrentStock,
    int MinimumStock,
    bool IsLowStock,
    bool IsActive,
    DateTime UpdatedAt);

/// <summary>Vista del catálogo para el punto de venta y la consulta de stock: no expone costos.</summary>
public sealed record PosProductDto(
    int Id,
    string Sku,
    string? Barcode,
    string Name,
    int CategoryId,
    string CategoryName,
    string BrandName,
    string UnitOfMeasureAbbreviation,
    decimal SalePrice,
    int CurrentStock,
    int MinimumStock,
    bool IsLowStock);

public sealed record ProductSearchQuery : PageQuery
{
    public string? Search { get; init; }
    public int? CategoryId { get; init; }
    public int? BrandId { get; init; }
    public bool LowStockOnly { get; init; }
    public bool IncludeInactive { get; init; }
}

public sealed record CreateProductRequest(
    string Sku,
    string? Barcode,
    string Name,
    int CategoryId,
    int BrandId,
    int UnitOfMeasureId,
    decimal CostPrice,
    decimal SalePrice,
    int MinimumStock,
    int InitialStock);

public sealed record UpdateProductRequest(
    string Sku,
    string? Barcode,
    string Name,
    int CategoryId,
    int BrandId,
    int UnitOfMeasureId,
    decimal CostPrice,
    decimal SalePrice,
    int MinimumStock);

public sealed class ProductSearchQueryValidator : PageQueryValidator<ProductSearchQuery>
{
    public ProductSearchQueryValidator()
    {
        RuleFor(query => query.Search).MaximumLength(Product.NameMaxLength).WithName("búsqueda");
    }
}

public sealed class CreateProductRequestValidator : AbstractValidator<CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(request => request.Sku).ValidSku();
        RuleFor(request => request.Barcode).ValidBarcode();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Product.NameMaxLength).WithName("nombre");
        RuleFor(request => request.CategoryId).GreaterThan(0).WithName("categoría");
        RuleFor(request => request.BrandId).GreaterThan(0).WithName("marca");
        RuleFor(request => request.UnitOfMeasureId).GreaterThan(0).WithName("unidad de medida");
        RuleFor(request => request.CostPrice).ValidMoney("precio de compra");
        RuleFor(request => request.SalePrice).ValidMoney("precio de venta");
        RuleFor(request => request.MinimumStock).InclusiveBetween(0, ProductRules.MaxStock).WithName("stock mínimo");
        RuleFor(request => request.InitialStock).InclusiveBetween(0, ProductRules.MaxStock).WithName("stock inicial");
    }
}

public sealed class UpdateProductRequestValidator : AbstractValidator<UpdateProductRequest>
{
    public UpdateProductRequestValidator()
    {
        RuleFor(request => request.Sku).ValidSku();
        RuleFor(request => request.Barcode).ValidBarcode();
        RuleFor(request => request.Name).NotEmpty().MaximumLength(Product.NameMaxLength).WithName("nombre");
        RuleFor(request => request.CategoryId).GreaterThan(0).WithName("categoría");
        RuleFor(request => request.BrandId).GreaterThan(0).WithName("marca");
        RuleFor(request => request.UnitOfMeasureId).GreaterThan(0).WithName("unidad de medida");
        RuleFor(request => request.CostPrice).ValidMoney("precio de compra");
        RuleFor(request => request.SalePrice).ValidMoney("precio de venta");
        RuleFor(request => request.MinimumStock).InclusiveBetween(0, ProductRules.MaxStock).WithName("stock mínimo");
    }
}

internal static class ProductRules
{
    public const int MaxStock = 100_000;
    public const decimal MaxMoney = 100_000_000m;

    public static IRuleBuilderOptions<T, string> ValidSku<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty()
            .MaximumLength(Product.SkuMaxLength)
            .Matches("^[A-Za-z0-9._-]+$").WithMessage("El SKU solo admite letras, números, punto, guion y guion bajo.")
            .WithName("SKU");

    public static IRuleBuilderOptions<T, string?> ValidBarcode<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .MaximumLength(Product.BarcodeMaxLength)
            .Matches("^[0-9A-Za-z-]*$").WithMessage("El código de barras solo admite letras, números y guiones.")
            .WithName("código de barras");

    public static IRuleBuilderOptions<T, decimal> ValidMoney<T>(this IRuleBuilder<T, decimal> rule, string fieldName) =>
        rule
            .InclusiveBetween(0, MaxMoney)
            .PrecisionScale(18, Product.CostDecimals, ignoreTrailingZeros: true)
            .WithName(fieldName);
}
