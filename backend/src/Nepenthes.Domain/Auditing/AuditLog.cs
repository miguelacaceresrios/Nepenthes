using Nepenthes.Domain.Identity;

namespace Nepenthes.Domain.Auditing;

public sealed class AuditLog
{
    public const int EntityTypeMaxLength = 60;
    public const int EntityIdMaxLength = 60;
    public const int ReasonMaxLength = 250;
    public const int IpAddressMaxLength = 45;

    private AuditLog()
    {
    }

    public AuditLog(
        int? userId,
        AuditAction action,
        string entityType,
        string entityId,
        string? oldValues,
        string? newValues,
        string? reason,
        string? ipAddress,
        DateTime occurredAt)
    {
        UserId = userId;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        OldValues = oldValues;
        NewValues = newValues;
        Reason = reason is { Length: > ReasonMaxLength } ? reason[..ReasonMaxLength] : reason;
        IpAddress = ipAddress;
        OccurredAt = occurredAt;
    }

    public long Id { get; private set; }
    public int? UserId { get; private set; }
    public User? User { get; private set; }
    public AuditAction Action { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? Reason { get; private set; }
    public string? IpAddress { get; private set; }
    public DateTime OccurredAt { get; private set; }
}
