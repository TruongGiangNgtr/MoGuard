using System.Text.Json;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Api.Common.Notifications;

// Stores one in-app notification (Data Model 3.14). Only adds to the context, saved with the caller's change.
// The template text (title, body) is built from template_code and payload by the notification endpoints (Phase 5).
public static class Notifier
{
    public static void Notify(this AppDbContext db, Guid recipientUserId, string templateCode, object payload,
        string? actionType = null, Guid? actionRefId = null, string? variant = null) =>
        db.Notifications.Add(new Notification
        {
            RecipientUserId = recipientUserId, TemplateCode = templateCode, Variant = variant, ActionType = actionType, ActionRefId = actionRefId,
            Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web),
        });
}
