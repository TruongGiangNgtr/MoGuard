using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Ai;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Notifications;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Features.ChatChecks;

public class ChatCheckForm
{
    public List<IFormFile>? Images { get; set; }
    public string? Text { get; set; }
    public bool Consent { get; set; }
}

// API Contract 3.5. The images and text live only in memory, from the request until the engine answers (BR-34, FR-CHAT-06).
[ApiController]
[Authorize]
public class ChatChecksController(AppDbContext db, IClock clock, IServiceScopeFactory scopes, ILogger<ChatChecksController> log) : ControllerBase
{
    [HttpPost("/v1/transfer-sessions/{sessionId:guid}/chat-checks")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Create(Guid sessionId, [FromForm] ChatCheckForm form, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var session = await db.TransferSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy phiên chuyển tiền.");
        if (session.Status != "OPEN")
            throw new ApiException("INVALID_STATE", 409, "Phiên chuyển tiền đã đóng.", new { currentStatus = session.Status });
        if (!form.Consent) throw new ApiException("VALIDATION_ERROR", 400, "Bạn cần đồng ý cho AI đọc nội dung này (consent phải là true).");

        var images = form.Images ?? [];
        var hasText = !string.IsNullOrWhiteSpace(form.Text);
        if (images.Count > 0 == hasText) throw new ApiException("VALIDATION_ERROR", 400, "Gửi từ 1 đến 3 ảnh hoặc chữ, không gửi cả hai.");
        if (hasText && form.Text!.Length > AiRules.MaxChars)
            throw new ApiException("VALIDATION_ERROR", 400, $"Chữ dán vào tối đa {AiRules.MaxChars} ký tự.");
        var payload = await ImageUploads.ReadAsync(images, ct);

        var now = clock.UtcNow;
        if (await db.RemainingTodayAsync(me, now, ct) <= 0)
            throw new ApiException("CHAT_DAILY_LIMIT", 429, "Bạn đã dùng hết lượt nhờ AI đọc trong hôm nay.");
        var check = new ChatCheck { SessionId = sessionId, UserId = me, InputType = hasText ? "TEXT" : "IMAGE", ImageCount = hasText ? null : images.Count };
        db.ChatChecks.Add(check);
        await db.SaveChangesAsync(ct);

        var request = new ChatAnalyzeRequest(Guid.NewGuid(), hasText ? null : payload, hasText ? form.Text : null);
        _ = Task.Run(() => AnalyzeAsync(check.Id, me, request)); // not tied to the request: the user keeps working (FR-CHAT-03)
        return Accepted(new { chatCheckId = check.Id, status = check.Status, remainingToday = await db.RemainingTodayAsync(me, now, ct) });
    }

    [HttpGet("/v1/chat-checks/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var c = await db.ChatChecks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.UserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy kết quả kiểm tra.");
        if (c.Status != "DONE") return Ok(new { chatCheckId = c.Id, status = c.Status });
        var signals = JsonSerializer.Deserialize<JsonElement>(c.ScamSignals ?? "[]");
        return Ok(new { chatCheckId = c.Id, status = c.Status, hasScamSignals = c.HasScamSignals, signals, summary = c.Summary });
    }

    // Runs after the response. Any failure ends as FAILED and the allowance is not refunded (API Contract 3.5, TC-CHAT-07).
    async Task AnalyzeAsync(Guid checkId, Guid userId, ChatAnalyzeRequest request)
    {
        using var scope = scopes.CreateScope();
        var scopedDb = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var engine = scope.ServiceProvider.GetRequiredService<IRiskEngineClient>();
        ChatAnalyzeResponse? result = null;
        try { result = await engine.AnalyzeChatAsync(request); }
        catch (Exception e) { log.LogWarning("Chat check {Id} failed: {Type}", checkId, e.GetType().Name); } // never log the content (BR-34)
        try
        {
            var check = await scopedDb.ChatChecks.FirstAsync(c => c.Id == checkId);
            check.CompletedAt = DateTimeOffset.UtcNow;
            if (result is null) check.Status = "FAILED";
            else
            {
                check.Status = "DONE";
                check.HasScamSignals = result.HasScamSignals;
                check.ScamSignals = JsonSerializer.Serialize(result.Signals, JsonSerializerOptions.Web);
                check.Summary = result.Summary.Length <= 500 ? result.Summary : result.Summary[..500];
                scopedDb.Notify(userId, result.HasScamSignals ? "N02" : "N03",
                    result.HasScamSignals ? new { signals = result.Signals.Select(s => s.Quote) } : new { clean = true }, "TRANSACTION", null);
            }
            await scopedDb.SaveChangesAsync();
        }
        catch (Exception e) { log.LogError("Chat check {Id} could not be saved: {Type}", checkId, e.GetType().Name); }
    }
}

// Shared by chat checks and the story: validates and base64-encodes the uploaded images, in memory only.
public static class ImageUploads
{
    public static async Task<List<ChatImage>> ReadAsync(IReadOnlyCollection<IFormFile> files, CancellationToken ct)
    {
        if (files.Count > AiRules.MaxImages) throw new ApiException("CHAT_TOO_MANY_IMAGES", 422, "Chỉ gửi tối đa 3 ảnh mỗi lần.");
        var list = new List<ChatImage>();
        foreach (var f in files)
        {
            if (f.Length > AiRules.MaxImageBytes) throw new ApiException("FILE_TOO_LARGE", 413, "Mỗi ảnh tối đa 5 MB.");
            if (!AiRules.ImageTypes.Contains(f.ContentType)) throw new ApiException("VALIDATION_ERROR", 400, "Ảnh phải là JPEG, PNG hoặc WebP.");
            using var ms = new MemoryStream();
            await f.CopyToAsync(ms, ct);
            list.Add(new ChatImage(f.ContentType, Convert.ToBase64String(ms.ToArray())));
        }
        return list;
    }
}
