using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nepenthes.Application.Common.Abstractions;
using Nepenthes.Application.Common.Time;
using Nepenthes.Domain.Auditing;

namespace Nepenthes.Application.Common.Auditing;

public interface IAuditLogger
{
    /// <summary>
    /// Agrega la entrada de auditoría al contexto; se persiste junto con el resto de cambios en el mismo SaveChanges.
    /// </summary>
    void Record(
        AuditAction action,
        string entityType,
        object entityId,
        object? oldValues = null,
        object? newValues = null,
        string? reason = null,
        int? actorUserId = null);
}

internal sealed class AuditLogger(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider) : IAuditLogger
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public void Record(
        AuditAction action,
        string entityType,
        object entityId,
        object? oldValues = null,
        object? newValues = null,
        string? reason = null,
        int? actorUserId = null)
    {
        var entry = new AuditLog(
            actorUserId ?? currentUser.UserId,
            action,
            entityType,
            Convert.ToString(entityId, CultureInfo.InvariantCulture) ?? string.Empty,
            Serialize(oldValues),
            Serialize(newValues),
            reason,
            currentUser.IpAddress,
            timeProvider.GetUtcDateTime());

        db.AuditLogs.Add(entry);
    }

    private static string? Serialize(object? values) =>
        values is null ? null : JsonSerializer.Serialize(values, SerializerOptions);
}
