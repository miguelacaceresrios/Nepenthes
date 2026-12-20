using System.Linq.Expressions;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Inventory;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Inventory.Products;

public sealed class ProductService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    StockAlertEvaluator stockAlertEvaluator,
    TimeProvider timeProvider)
{
    private static readonly Expression<Func<Product, ProductDto>> ToDto = product => new ProductDto(
        product.Id,
        product.Sku,
        product.Barcode,
        product.Name,
        product.CategoryId,
        product.Category.Name,
        product.BrandId,
        product.Brand.Name,
        product.UnitOfMeasureId,
        product.UnitOfMeasure.Abbreviation,
        product.CostPrice,
        product.SalePrice,
        product.CurrentStock,
        product.MinimumStock,
        product.CurrentStock <= product.MinimumStock,
        product.IsActive,
        product.UpdatedAt);

    public async Task<PagedResult<ProductDto>> SearchAsync(ProductSearchQuery query, CancellationToken cancellationToken)
    {
        var products = db.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            products = products.Where(product =>
                product.Name.Contains(term) || product.Sku.Contains(term) || product.Barcode == term);
        }

        if (query.CategoryId is { } categoryId)
        {
            products = products.Where(product => product.CategoryId == categoryId);
        }

        if (query.BrandId is { } brandId)
        {
            products = products.Where(product => product.BrandId == brandId);
        }

        if (query.LowStockOnly)
        {
            products = products.Where(product => product.CurrentStock <= product.MinimumStock);
        }

        if (!query.IncludeInactive)
        {
            products = products.Where(product => product.IsActive);
        }

        return await products
            .OrderBy(product => product.Name)
            .ThenBy(product => product.Id)
            .ToPagedResultAsync(ToDto, query, cancellationToken);
    }

    public async Task<IReadOnlyList<PosProductDto>> GetPosCatalogAsync(CancellationToken cancellationToken) =>
        await db.Products
            .AsNoTracking()
            .Where(product => product.IsActive)
            .OrderBy(product => product.Name)
            .Select(product => new PosProductDto(
                product.Id,
                product.Sku,
                product.Barcode,
                product.Name,
                product.CategoryId,
                product.Category.Name,
                product.Brand.Name,
                product.UnitOfMeasure.Abbreviation,
                product.SalePrice,
                product.CurrentStock,
                product.MinimumStock,
                product.CurrentStock <= product.MinimumStock))
            .ToListAsync(cancellationToken);

    public async Task<ProductDto> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.Products.AsNoTracking().Where(product => product.Id == id).Select(ToDto).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Producto", id);

    public async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        await EnsureReferencesExistAsync(request.CategoryId, request.BrandId, request.UnitOfMeasureId, cancellationToken);
        await EnsureCodesAreAvailableAsync(request.Sku, request.Barcode, excludeId: null, cancellationToken);

        var product = new Product(
            request.Sku,
            request.Barcode,
            request.Name,
            request.CategoryId,
            request.BrandId,
            request.UnitOfMeasureId,
            request.CostPrice,
            request.SalePrice,
            request.MinimumStock);
        db.Products.Add(product);

        if (request.InitialStock > 0)
        {
            var movement = product.IncreaseStock(
                MovementType.AdjustmentIn,
                request.InitialStock,
                product.CostPrice,
                currentUser.RequireUserId(),
                timeProvider.GetUtcDateTime(),
                "Stock inicial");
            db.InventoryMovements.Add(movement);
        }

        await stockAlertEvaluator.EvaluateAsync([product], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(product.Id, cancellationToken);
    }

    public async Task<ProductDto> UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        var product = await FindAsync(id, cancellationToken);
        await EnsureReferencesExistAsync(request.CategoryId, request.BrandId, request.UnitOfMeasureId, cancellationToken);
        await EnsureCodesAreAvailableAsync(request.Sku, request.Barcode, id, cancellationToken);

        var previousPrices = new { product.CostPrice, product.SalePrice };

        product.UpdateDetails(
            request.Sku,
            request.Barcode,
            request.Name,
            request.CategoryId,
            request.BrandId,
            request.UnitOfMeasureId,
            request.MinimumStock);
        product.SetPrices(request.CostPrice, request.SalePrice);

        if (previousPrices.CostPrice != product.CostPrice || previousPrices.SalePrice != product.SalePrice)
        {
            auditLogger.Record(
                AuditAction.ProductPriceChanged,
                nameof(Product),
                product.Id,
                previousPrices,
                new { product.CostPrice, product.SalePrice });
        }

        await stockAlertEvaluator.EvaluateAsync([product], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        var product = await FindAsync(id, cancellationToken);
        product.SetActive(isActive);
        await stockAlertEvaluator.EvaluateAsync([product], cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<Product> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Products.FirstOrDefaultAsync(product => product.Id == id, cancellationToken)
        ?? throw new NotFoundException("Producto", id);

    private async Task EnsureReferencesExistAsync(int categoryId, int brandId, int unitOfMeasureId, CancellationToken cancellationToken)
    {
        if (!await db.Categories.AnyAsync(category => category.Id == categoryId, cancellationToken))
        {
            throw new NotFoundException("Categoría", categoryId);
        }

        if (!await db.Brands.AnyAsync(brand => brand.Id == brandId, cancellationToken))
        {
            throw new NotFoundException("Marca", brandId);
        }

        if (!await db.UnitsOfMeasure.AnyAsync(unit => unit.Id == unitOfMeasureId, cancellationToken))
        {
            throw new NotFoundException("Unidad de medida", unitOfMeasureId);
        }
    }

    private async Task EnsureCodesAreAvailableAsync(string sku, string? barcode, int? excludeId, CancellationToken cancellationToken)
    {
        var normalizedSku = sku.Trim().ToUpperInvariant();
        if (await db.Products.AnyAsync(product => product.Sku == normalizedSku && product.Id != excludeId, cancellationToken))
        {
            throw new ConflictException("product.duplicate_sku", $"Ya existe un producto con el SKU '{normalizedSku}'.");
        }

        var normalizedBarcode = barcode?.Trim();
        if (!string.IsNullOrEmpty(normalizedBarcode)
            && await db.Products.AnyAsync(product => product.Barcode == normalizedBarcode && product.Id != excludeId, cancellationToken))
        {
            throw new ConflictException("product.duplicate_barcode", $"Ya existe un producto con el código de barras '{normalizedBarcode}'.");
        }
    }
}
