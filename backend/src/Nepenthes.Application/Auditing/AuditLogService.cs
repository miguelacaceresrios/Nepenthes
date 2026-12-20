using FluentValidation;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Paging;
using Nepenthes.Application.Common.Time;
using Nepenthes.Domain.Auditing;
using Microsoft.EntityFrameworkCore;

namespace Nepenthes.Application.Auditing;

public sealed record AuditLogDto(
    long Id,
    DateTime OccurredAt,
    int? UserId,
    string? UserName,
    AuditAction Action,
    string EntityType,
    string EntityId,
    string? OldValues,
    string? NewValues,
    string? Reason,
    string? IpAddress);

public sealed record AuditLogQuery : PageQuery
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public AuditAction? Action { get; init; }
    public int? UserId { get; init; }
    public string? EntityType { get; init; }
    public string? EntityId { get; init; }
}

public sealed class AuditLogQueryValidator : PageQueryValidator<AuditLogQuery>
{
    public AuditLogQueryValidator()
    {
        RuleFor(query => query.Action).IsInEnum().WithName("acción");
        RuleFor(query => query.EntityType).MaximumLength(AuditLog.EntityTypeMaxLength).WithName("entidad");
        RuleFor(query => query.EntityId).MaximumLength(AuditLog.EntityIdMaxLength).WithName("id de entidad");
        RuleFor(query => query.To)
            .GreaterThanOrEqualTo(query => query.From)
            .When(query => query.From is not null && query.To is not null)
            .WithMessage("La fecha final debe ser igual o posterior a la inicial.");
    }
}

public sealed class AuditLogService(IAppDbContext db, BusinessCalendar calendar)
{
    public async Task<PagedResult<AuditLogDto>> SearchAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        var logs = db.AuditLogs.AsNoTracking();
        var timeZone = await calendar.GetTimeZoneAsync(cancellationToken);

        if (query.From is { } from)
        {
            var fromUtc = BusinessCalendar.StartOfDayUtc(from, timeZone);
            logs = logs.Where(log => log.OccurredAt >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = BusinessCalendar.StartOfDayUtc(to.AddDays(1), timeZone);
            logs = logs.Where(log => log.OccurredAt < toUtc);
        }

        if (query.Action is { } action)
        {
            logs = logs.Where(log => log.Action == action);
        }

        if (query.UserId is { } userId)
        {
            logs = logs.Where(log => log.UserId == userId);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            logs = logs.Where(log => log.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            logs = logs.Where(log => log.EntityId == query.EntityId);
        }

        return await logs
            .OrderByDescending(log => log.Id)
            .ToPagedResultAsync(
                log => new AuditLogDto(
                    log.Id,
                    log.OccurredAt,
                    log.UserId,
                    log.User != null ? log.User.FullName : null,
                    log.Action,
                    log.EntityType,
                    log.EntityId,
                    log.OldValues,
                    log.NewValues,
                    log.Reason,
                    log.IpAddress),
                query,
                cancellationToken);
    }
}
