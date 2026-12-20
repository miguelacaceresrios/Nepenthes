using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Persistence;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Purchasing;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Purchasing.Purchases;

public sealed class PurchaseService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    StockAlertEvaluator stockAlertEvaluator,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<PurchaseSummaryDto>> SearchAsync(PurchaseSearchQuery query, CancellationToken cancellationToken)
    {
        var purchases = db.Purchases.AsNoTracking();

        if (query.SupplierId is { } supplierId)
        {
            purchases = purchases.Where(purchase => purchase.SupplierId == supplierId);
        }

        if (query.From is { } from)
        {
            purchases = purchases.Where(purchase => purchase.PurchaseDate >= from);
        }

        if (query.To is { } to)
        {
            purchases = purchases.Where(purchase => purchase.PurchaseDate <= to);
        }

        if (query.Status is { } status)
        {
            purchases = purchases.Where(purchase => purchase.Status == status);
        }

        return await purchases
            .OrderByDescending(purchase => purchase.PurchaseDate)
            .ThenByDescending(purchase => purchase.Id)
            .ToPagedResultAsync(
                purchase => new PurchaseSummaryDto(
                    purchase.Id,
                    purchase.PurchaseDate,
                    purchase.SupplierId,
                    purchase.Supplier.Name,
                    purchase.SupplierInvoiceNumber,
                    purchase.Total,
                    purchase.Items.Count,
                    purchase.Status,
                    purchase.RegisteredBy.FullName,
                    purchase.CreatedAt),
                query,
                cancellationToken);
    }

    public async Task<PurchaseDetailDto> GetAsync(int id, CancellationToken cancellationToken) =>
        await db.Purchases
            .AsNoTracking()
            .Where(purchase => purchase.Id == id)
            .Select(purchase => new PurchaseDetailDto(
                purchase.Id,
                purchase.PurchaseDate,
                purchase.SupplierId,
                purchase.Supplier.Name,
                purchase.SupplierInvoiceNumber,
                purchase.Notes,
                purchase.Total,
                purchase.Status,
                purchase.RegisteredBy.FullName,
                purchase.CreatedAt,
                purchase.VoidedAt,
                purchase.VoidedBy != null ? purchase.VoidedBy.FullName : null,
                purchase.VoidReason,
                purchase.Items
                    .OrderBy(item => item.Id)
                    .Select(item => new PurchaseItemDto(
                        item.ProductId,
                        item.Product.Name,
                        item.Product.Sku,
                        item.Quantity,
                        item.UnitCost,
                        item.LineTotal))
                    .ToList()))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Compra", id);

    public async Task<PurchaseDetailDto> RegisterAsync(RegisterPurchaseRequest request, CancellationToken cancellationToken)
    {
        var purchaseId = await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var supplier = await db.Suppliers.FirstOrDefaultAsync(item => item.Id == request.SupplierId, cancellationToken)
                ?? throw new NotFoundException("Proveedor", request.SupplierId);

            await EnsureInvoiceIsNotDuplicatedAsync(supplier.Id, request.SupplierInvoiceNumber, cancellationToken);

            var productIds = request.Items.Select(item => item.ProductId).Distinct().ToList();
            var products = await db.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            var missingProductId = productIds.FirstOrDefault(productId => !products.ContainsKey(productId));
            if (missingProductId != 0)
            {
                throw new NotFoundException("Producto", missingProductId);
            }

            var purchase = Purchase.Register(
                supplier,
                request.SupplierInvoiceNumber,
                request.PurchaseDate,
                request.Notes,
                request.Items.Select(item => new PurchaseLine(products[item.ProductId], item.Quantity, item.UnitCost)).ToList(),
                currentUser.RequireUserId(),
                timeProvider.GetUtcDateTime());

            db.Purchases.Add(purchase);
            await stockAlertEvaluator.EvaluateAsync(products.Values, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return purchase.Id;
        });

        return await GetAsync(purchaseId, cancellationToken);
    }

    public async Task<PurchaseDetailDto> VoidAsync(int id, VoidPurchaseRequest request, CancellationToken cancellationToken)
    {
        await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var purchase = await db.Purchases
                .Include(item => item.Items)
                .ThenInclude(item => item.Product)
                .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
                ?? throw new NotFoundException("Compra", id);

            purchase.Void(currentUser.RequireUserId(), request.Reason, timeProvider.GetUtcDateTime());

            auditLogger.Record(
                AuditAction.PurchaseVoided,
                nameof(Purchase),
                purchase.Id,
                new { purchase.Total, purchase.SupplierInvoiceNumber, Status = PurchaseStatus.Received },
                new { purchase.Status },
                request.Reason);

            await stockAlertEvaluator.EvaluateAsync(purchase.Items.Select(item => item.Product), cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return purchase.Id;
        });

        return await GetAsync(id, cancellationToken);
    }

    private async Task EnsureInvoiceIsNotDuplicatedAsync(int supplierId, string? invoiceNumber, CancellationToken cancellationToken)
    {
        var normalized = invoiceNumber?.Trim();
        if (string.IsNullOrEmpty(normalized))
        {
            return;
        }

        var exists = await db.Purchases.AnyAsync(
            purchase => purchase.SupplierId == supplierId
                && purchase.SupplierInvoiceNumber == normalized
                && purchase.Status == PurchaseStatus.Received,
            cancellationToken);

        if (exists)
        {
            throw new ConflictException(
                "purchase.duplicate_invoice",
                $"La factura '{normalized}' de este proveedor ya está registrada.");
        }
    }
}
