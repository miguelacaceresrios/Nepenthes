using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Time;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Inventory.Alerts;

public sealed record StockAlertDto(
    int Id,
    int ProductId,
    string ProductName,
    string Sku,
    int CurrentStock,
    int MinimumStock,
    int StockAtTrigger,
    DateTime TriggeredAt,
    DateTime? AcknowledgedAt,
    string? AcknowledgedByName);

public sealed record StockAlertCountDto(int Open, int Unacknowledged);

public sealed class StockAlertService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<StockAlertDto>> GetOpenAsync(CancellationToken cancellationToken) =>
        await db.StockAlerts
            .AsNoTracking()
            .Where(alert => alert.ResolvedAt == null)
            .OrderBy(alert => alert.AcknowledgedAt != null)
            .ThenByDescending(alert => alert.TriggeredAt)
            .Select(alert => new StockAlertDto(
                alert.Id,
                alert.ProductId,
                alert.Product.Name,
                alert.Product.Sku,
                alert.Product.CurrentStock,
                alert.Product.MinimumStock,
                alert.StockAtTrigger,
                alert.TriggeredAt,
                alert.AcknowledgedAt,
                alert.AcknowledgedBy != null ? alert.AcknowledgedBy.FullName : null))
            .ToListAsync(cancellationToken);

    public async Task<StockAlertCountDto> CountOpenAsync(CancellationToken cancellationToken)
    {
        var open = await db.StockAlerts.CountAsync(alert => alert.ResolvedAt == null, cancellationToken);
        var unacknowledged = await db.StockAlerts.CountAsync(
            alert => alert.ResolvedAt == null && alert.AcknowledgedAt == null,
            cancellationToken);

        return new StockAlertCountDto(open, unacknowledged);
    }

    public async Task AcknowledgeAsync(int id, CancellationToken cancellationToken)
    {
        var alert = await db.StockAlerts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Alerta", id);

        alert.Acknowledge(currentUser.RequireUserId(), timeProvider.GetUtcDateTime());
        await db.SaveChangesAsync(cancellationToken);
    }
}
