using System.Linq.Expressions;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Auditing;
using Nepenthes.Application.Common.Exceptions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Persistence;
using Nepenthes.Application.Common.Time;
using Nepenthes.Domain.Auditing;
using Nepenthes.Domain.Sales;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Sales.CashShifts;

public sealed class CashShiftService(
    IAppDbContext db,
    ICurrentUser currentUser,
    IAuditLogger auditLogger,
    BusinessCalendar calendar,
    TimeProvider timeProvider)
{
    private static readonly Expression<Func<CashShift, ShiftRow>> ToRow = shift => new ShiftRow(
        shift.Id,
        shift.CashierId,
        shift.Cashier.FullName,
        shift.OpenedAt,
        shift.OpeningAmount,
        shift.ExpectedAmount,
        shift.SalesCount,
        shift.ClosedAt,
        shift.ClosedBy != null ? shift.ClosedBy.FullName : null,
        shift.CountedAmount,
        shift.Note);

    public async Task<CashShiftDto?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        var row = await db.CashShifts
            .AsNoTracking()
            .Where(shift => shift.CashierId == userId && shift.ClosedAt == null)
            .Select(ToRow)
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? null : ToDto(row);
    }

    public async Task<CashShiftDto> OpenAsync(OpenCashShiftRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.RequireUserId();
        if (await db.CashShifts.AnyAsync(shift => shift.CashierId == userId && shift.ClosedAt == null, cancellationToken))
        {
            // Dos aperturas a la vez pasan esta revisión; a la segunda la frena el índice único.
            throw new ConflictException("cash_shift.already_open", "Ya tienes un turno de caja abierto.");
        }

        var opened = CashShift.Open(userId, request.OpeningAmount, timeProvider.GetUtcDateTime());
        db.CashShifts.Add(opened);
        await db.SaveChangesAsync(cancellationToken);

        return (await GetAsync(opened.Id, cancellationToken)).Shift;
    }

    public Task<CashShiftDetailDto> AddMovementAsync(CashMovementRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(
            () => db.RequireOpenShiftAsync(currentUser.RequireUserId(), cancellationToken),
            (shift, userId, now) =>
            {
                shift.AddMovement(request.Type, request.Amount, request.Reason, userId, now);
                auditLogger.Record(
                    AuditAction.CashMovementRecorded,
                    nameof(CashShift),
                    shift.Id,
                    newValues: new { request.Type, request.Amount },
                    reason: request.Reason);
            },
            cancellationToken);

    /// <summary>Cierra el turno propio. Un administrador puede cerrar el de otra persona, por ejemplo si se fue sin cerrarlo.</summary>
    public Task<CashShiftDetailDto> CloseAsync(int id, CloseCashShiftRequest request, CancellationToken cancellationToken) =>
        ChangeAsync(
            async () =>
            {
                var shift = await db.CashShifts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
                    ?? throw new NotFoundException("Turno de caja", id);
                EnsureCanAccess(shift.CashierId);
                return shift;
            },
            (shift, userId, now) =>
            {
                shift.Close(request.CountedAmount, request.Note, userId, now);
                auditLogger.Record(
                    AuditAction.CashShiftClosed,
                    nameof(CashShift),
                    shift.Id,
                    newValues: new { shift.ExpectedAmount, shift.CountedAmount, shift.Difference },
                    reason: shift.Note);
            },
            cancellationToken);

    public async Task<CashShiftDetailDto> GetAsync(int id, CancellationToken cancellationToken)
    {
        var row = await db.CashShifts
            .AsNoTracking()
            .Where(shift => shift.Id == id)
            .Select(ToRow)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Turno de caja", id);

        EnsureCanAccess(row.CashierId);

        var movements = await db.CashMovements
            .AsNoTracking()
            .Where(movement => movement.CashShiftId == id)
            .OrderBy(movement => movement.Id)
            .Select(movement => new CashMovementDto(
                movement.Id, movement.OccurredAt, movement.Type, movement.Amount, movement.Reason, movement.User.FullName))
            .ToListAsync(cancellationToken);

        return new CashShiftDetailDto(
            ToDto(row),
            IsBlind(row) ? null : await GetTotalsAsync(row, cancellationToken),
            movements);
    }

    public async Task<PagedResult<CashShiftDto>> SearchAsync(CashShiftSearchQuery query, CancellationToken cancellationToken)
    {
        var shifts = db.CashShifts.AsNoTracking();
        var cashierId = currentUser.IsAdmin() ? query.CashierId : currentUser.RequireUserId();
        if (cashierId is { } id)
        {
            shifts = shifts.Where(shift => shift.CashierId == id);
        }

        var timeZone = await calendar.GetTimeZoneAsync(cancellationToken);
        if (query.From is { } from)
        {
            var fromUtc = BusinessCalendar.StartOfDayUtc(from, timeZone);
            shifts = shifts.Where(shift => shift.OpenedAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = BusinessCalendar.StartOfDayUtc(to.AddDays(1), timeZone);
            shifts = shifts.Where(shift => shift.OpenedAt < toUtc);
        }

        var page = await shifts
            .OrderByDescending(shift => shift.OpenedAt)
            .ThenByDescending(shift => shift.Id)
            .ToPagedResultAsync(ToRow, query, cancellationToken);

        return new PagedResult<CashShiftDto>([.. page.Items.Select(ToDto)], page.Page, page.PageSize, page.TotalCount);
    }

    private async Task<CashShiftDetailDto> ChangeAsync(
        Func<Task<CashShift>> load, Action<CashShift, int, DateTime> change, CancellationToken cancellationToken)
    {
        var id = await ConcurrencyRetry.ExecuteAsync(db, async () =>
        {
            var shift = await load();
            change(shift, currentUser.RequireUserId(), timeProvider.GetUtcDateTime());
            await db.SaveChangesAsync(cancellationToken);
            return shift.Id;
        });

        return await GetAsync(id, cancellationToken);
    }

    /// <summary>Una venta anulada después del cierre sigue contando en su turno: ese dinero sí estaba en la caja.</summary>
    private async Task<IReadOnlyList<CashShiftMethodTotalDto>> GetTotalsAsync(ShiftRow shift, CancellationToken cancellationToken)
    {
        var closedAt = shift.ClosedAt;
        var totals = await db.Sales
            .AsNoTracking()
            .Where(sale => sale.CashShiftId == shift.Id
                && (sale.Status == SaleStatus.Completed || (closedAt != null && sale.VoidedAt > closedAt)))
            .GroupBy(sale => sale.PaymentMethod)
            .Select(group => new { Method = group.Key, Count = group.Count(), Total = group.Sum(sale => sale.Total) })
            .ToListAsync(cancellationToken);

        return [.. totals.OrderBy(total => total.Method).Select(total => new CashShiftMethodTotalDto(total.Method, total.Count, total.Total))];
    }

    private void EnsureCanAccess(int cashierId)
    {
        if (!currentUser.IsAdmin() && cashierId != currentUser.RequireUserId())
        {
            throw new ForbiddenException("cash_shift.not_allowed", "Solo puedes consultar y cerrar tus propios turnos de caja.");
        }
    }

    private bool IsBlind(ShiftRow shift) => shift.ClosedAt is null && shift.CashierId == currentUser.UserId;

    private CashShiftDto ToDto(ShiftRow shift) => new(
        shift.Id,
        CashShift.FormatNumber(shift.Id),
        shift.CashierId,
        shift.CashierName,
        shift.OpenedAt,
        shift.OpeningAmount,
        shift.SalesCount,
        shift.ClosedAt,
        shift.ClosedByName,
        IsBlind(shift) ? null : shift.ExpectedAmount,
        shift.CountedAmount,
        shift.CountedAmount - shift.ExpectedAmount,
        shift.Note);

    private sealed record ShiftRow(
        int Id,
        int CashierId,
        string CashierName,
        DateTime OpenedAt,
        decimal OpeningAmount,
        decimal ExpectedAmount,
        int SalesCount,
        DateTime? ClosedAt,
        string? ClosedByName,
        decimal? CountedAmount,
        string? Note);
}

internal static class OpenShiftQueries
{
    public static async Task<CashShift> RequireOpenShiftAsync(this IAppDbContext db, int userId, CancellationToken cancellationToken) =>
        await db.CashShifts.FirstOrDefaultAsync(shift => shift.CashierId == userId && shift.ClosedAt == null, cancellationToken)
        ?? throw new ConflictException("cash_shift.required", "Abre un turno de caja para continuar.");
}
