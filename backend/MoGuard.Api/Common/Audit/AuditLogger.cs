using System.Text.Json;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Common.Audit;

// NFR-06: one audit row per recorded action. Only adds to the context: it is saved, or lost, together with the caller's change.
public static class AuditLogger
{
    public static void Log(this AppDbContext db, Guid? actorUserId, string action, string entityType, Guid? entityId, object? details = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId, Action = action, EntityType = entityType, EntityId = entityId,
            Details = details is null ? null : JsonSerializer.Serialize(details, JsonSerializerOptions.Web),
        });
}
