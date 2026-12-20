using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Persistence;
using Nepenthes.Application.Common.Time;
using Nepenthes.Application.Inventory.Alerts;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Catalog;
using Nepenthes.Domain.Inventory;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Inventory.Movements;

public sealed class InventoryMovementService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    StockAlertEvaluator stockAlertEvaluator,
    BusinessCalendar calendar,
    TimeProvider timeProvider)
{
    public async Task<PagedResult<InventoryMovementDto>> SearchAsync(MovementSearchQuery query, CancellationToken cancellationToken)
    {
        var movements = db.InventoryMovements.AsNoTracking();

        if (query.ProductId is { } productId)
        {
            movements = movements.Where(movement => movement.ProductId == productId);
        }

        if (query.Type is { } type)
        {
            movements = movements.Where(movement => movement.Type == type);
        }

        var timeZone = await calendar.GetTimeZoneAsync(cancellationToken);
        if (query.From is { } from)
        {
            var fromUtc = BusinessCalendar.StartOfDayUtc(from, timeZone);
            movements = movements.Where(movement => movement.OccurredAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = BusinessCalendar.StartOfDayUtc(to.AddDays(1), timeZone);
            movements = movements.Where(movement => movement.OccurredAt < toUtc);
        }

        var page = await movements
            .OrderByDescending(movement => movement.Id)
            .ToPagedResultAsync(
                movement => new
                {
                    movement.Id,
                    movement.OccurredAt,
                    movement.ProductId,
                    ProductName = movement.Product.Name,
                    movement.Product.Sku,
                    movement.Type,
                    movement.Quantity,
                    movement.StockBefore,
                    movement.StockAfter,
                    movement.UnitCost,
                    movement.Reason,
                    movement.SaleId,
                    movement.PurchaseId,
                    UserName = movement.User.FullName,
                },
                query,
                cancellationToken);

        var items = page.Items
            .Select(movement => new InventoryMovementDto(
                movement.Id,
                movement.OccurredAt,
                movement.ProductId,
                movement.ProductName,
                movement.Sku,
                movement.Type,
                movement.Quantity,
                movement.StockBefore,
                movement.StockAfter,
                movement.UnitCost,
                movement.Reason,
                movement.SaleId,
                movement.SaleId is { } saleId ? Sale.FormatNumber(saleId) : null,
                movement.PurchaseId,
                movement.UserName))
            .ToList();

        return new PagedResult<InventoryMovementDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public Task<StockAdjustmentResultDto> AdjustAsync(StockAdjustmentRequest request, CancellationToken cancellationToken) =>
        ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var product = await db.Products.FirstOrDefaultAsync(item => item.Id == request.ProductId, cancellationToken)
                ?? throw new NotFoundException("Producto", request.ProductId);

            var userId = currentUser.RequireUserId();
            var now = timeProvider.GetUtcDateTime();
            var stockBefore = product.CurrentStock;

            var movement = ApplyAdjustment(product, request, userId, now)
                ?? throw new ConflictException(
                    "inventory.no_difference",
                    "El stock contado coincide con el del sistema; no se registró ningún ajuste.");

            db.InventoryMovements.Add(movement);

            auditLogger.Record(
                request.Kind == StockAdjustmentKind.Waste ? AuditAction.WasteRecorded : AuditAction.StockAdjusted,
                nameof(Product),
                product.Id,
                new { Stock = stockBefore },
                new { Stock = product.CurrentStock, MovementType = movement.Type, movement.Quantity, request.Kind },
                request.Reason);

            await stockAlertEvaluator.EvaluateAsync([product], cancellationToken);
            await db.SaveChangesAsync(cancellationToken);

            return new StockAdjustmentResultDto(product.Id, stockBefore, product.CurrentStock, movement.Type);
        });

    private static InventoryMovement? ApplyAdjustment(Product product, StockAdjustmentRequest request, int userId, DateTime now) =>
        request.Kind switch
        {
            StockAdjustmentKind.Entry =>
                product.IncreaseStock(MovementType.AdjustmentIn, request.Quantity, product.CostPrice, userId, now, request.Reason),
            StockAdjustmentKind.Exit =>
                product.DecreaseStock(MovementType.AdjustmentOut, request.Quantity, userId, now, request.Reason),
            StockAdjustmentKind.Waste =>
                product.DecreaseStock(MovementType.Waste, request.Quantity, userId, now, request.Reason),
            StockAdjustmentKind.PhysicalCount =>
                product.AdjustToCountedStock(request.Quantity, userId, now, request.Reason),
            _ => throw new ArgumentOutOfRangeException(nameof(request), request.Kind, "Tipo de ajuste no soportado."),
        };
}
