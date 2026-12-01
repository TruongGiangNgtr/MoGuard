using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Api.Features.Notifications;

[ApiController]
[Authorize]
public class NotificationsController(AppDbContext db, IClock clock) : ControllerBase
{
    // A row gets its created_at when the entity is built, a moment before its transaction commits. Re-sending the last
    // few seconds keeps a row that committed late from falling between two polls; the client drops repeats by notificationId.
    static readonly TimeSpan Overlap = TimeSpan.FromSeconds(10);
    const int MaxItems = 100;

    // API Contract 3.11. Newest first; without `since`, the latest 100.
    [HttpGet("/v1/notifications")]
    public async Task<IActionResult> List(DateTimeOffset? since, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var serverTime = clock.UtcNow;
        var from = since - Overlap;
        var rows = await db.Notifications.Where(n => n.RecipientUserId == me && (from == null || n.CreatedAt > from))
            .OrderByDescending(n => n.CreatedAt).Take(MaxItems).ToListAsync(ct);
        var unread = await db.Notifications.CountAsync(n => n.RecipientUserId == me && n.ReadAt == null, ct);

        var items = new List<object>(rows.Count);
        foreach (var n in rows)
        {
            var (title, body) = await NotificationText.RenderAsync(db, n, ct);
            items.Add(new
            {
                notificationId = n.Id, templateCode = n.TemplateCode, variant = n.Variant, createdAt = n.CreatedAt, read = n.ReadAt != null, title, body,
                action = n.ActionType is null ? null : new { type = n.ActionType, refId = n.ActionRefId },
            });
        }
        return Ok(new { serverTime, unreadCount = unread, items });
    }

    // Idempotent: reading twice keeps the first read_at. Another user's notification looks like it does not exist.
    [HttpPost("/v1/notifications/{notificationId:guid}/read")]
    public async Task<IActionResult> Read(Guid notificationId, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.RecipientUserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy thông báo.");
        if (n.ReadAt is null)
        {
            n.ReadAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        var unread = await db.Notifications.CountAsync(x => x.RecipientUserId == me && x.ReadAt == null, ct);
        return Ok(new { notificationId = n.Id, read = true, unreadCount = unread });
    }
}
