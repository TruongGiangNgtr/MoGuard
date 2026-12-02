using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Common.Ai;

// Rules shared by submit, chat checks and verification (SRS BR-06 to BR-09, BR-38, BR-39). Lives in Common so no feature calls another.
public static class AiRules
{
    public const int DailyLimit = 10; // BR-08
    public const int MaxImages = 3;
    public const int MaxImageBytes = 5 * 1024 * 1024;
    public const int MaxChars = 5000;
    public const int StoryMinChars = 30; // BR-38
    public static readonly TimeSpan ChatWait = TimeSpan.FromSeconds(8); // BR-09
    public static readonly TimeSpan HoldWindow = TimeSpan.FromHours(24); // BR-39
    public static readonly string[] ImageTypes = ["image/png", "image/jpeg", "image/webp"];

    public static readonly string[] DefaultStoryPrompts =
        ["Ai bảo bạn chuyển khoản này?", "Bạn biết người nhận qua đâu?", "Có ai dặn bạn giữ bí mật không?"];

    // Chat checks and stories share one allowance per Vietnam day.
    public static async Task<int> RemainingTodayAsync(this AppDbContext db, Guid userId, DateTimeOffset now, CancellationToken ct)
    {
        var start = new DateTimeOffset(UserRules.TodayVn(now).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime(); // Npgsql timestamptz accepts only offset 0
        var used = await db.ChatChecks.CountAsync(c => c.UserId == userId && c.CreatedAt >= start, ct)
            + await db.Verifications.CountAsync(v => v.UserId == userId && v.SubmittedAt >= start, ct);
        return Math.Max(0, DailyLimit - used);
    }

    // Signals of the chat checks already DONE in the session, merged into every assessment (FR-CHAT-05, BR-07).
    public static async Task<List<ChatSignal>> ChatSignalsAsync(this AppDbContext db, Guid sessionId, CancellationToken ct)
    {
        var json = await db.ChatChecks.Where(c => c.SessionId == sessionId && c.Status == "DONE" && c.HasScamSignals == true)
            .OrderBy(c => c.CreatedAt).Select(c => c.ScamSignals).ToListAsync(ct);
        return json.SelectMany(j => JsonSerializer.Deserialize<List<ChatSignal>>(j ?? "[]", JsonSerializerOptions.Web) ?? [])
            .DistinctBy(s => (s.Type, s.Quote)).ToList();
    }

    // BR-39: a SCAM_LIKELY verdict on this recipient in the last 24 hours holds every new transfer to them.
    public static async Task<HoldInfo?> ActiveHoldAsync(this AppDbContext db, Guid userId, string recipientKey, DateTimeOffset now, CancellationToken ct)
    {
        var since = now - HoldWindow;
        var hit = await (from v in db.Verifications join t in db.Transactions on v.TransactionId equals t.Id
                         where v.UserId == userId && v.Verdict == "SCAM_LIKELY" && t.RecipientKey == recipientKey && v.CompletedAt > since
                         orderby v.CompletedAt descending select new { v.CompletedAt, v.ScenarioType, v.GuardianSummary, v.Signals }).FirstOrDefaultAsync(ct);
        return hit is null ? null : new HoldInfo(hit.CompletedAt!.Value, hit.CompletedAt.Value + HoldWindow, hit.ScenarioType ?? "OTHER_SCAM",
            SummarySnapshot(hit.GuardianSummary ?? "", hit.ScenarioType ?? "OTHER_SCAM", hit.Signals ?? "[]"));
    }

    // What guardians see of the AI reading (FR-GRD-04, BR-34): the summary, scenario and quotes only.
    public static string SummarySnapshot(string summary, string scenarioType, string signalsJson) =>
        JsonSerializer.Serialize(new { summary, scenarioType, signals = JsonSerializer.Deserialize<JsonElement>(signalsJson) }, JsonSerializerOptions.Web);

    // BR-06: AI can lower AI_VERIFY to WARN only for a PLAUSIBLE verdict, no chat or story signals, no auxiliary signals, and a recipient not FAMILIAR.
    public static bool CanLowerToWarn(string verdict, bool hasSignals) => verdict == "PLAUSIBLE" && !hasSignals;

    // SRS 5.1 for a verdict the engine did not return (BR-38 fallbacks): UNCERTAIN always goes to the guardians, never held.
    public static string FallbackOutcome => "GUARDIAN_REQUIRED";

    public static string HoldHint(HoldInfo h, DateTimeOffset now)
    {
        var vn = TimeSpan.FromHours(7);
        string F(DateTimeOffset t) => t.ToOffset(vn).ToString("HH:mm 'ngày' dd/MM/yyyy");
        return $"Tài khoản này vừa được AI nhận ra dấu hiệu lừa đảo lúc {F(h.DetectedAt)}. Giao dịch tới tài khoản này sẽ được tạm giữ chờ người thân duyệt đến {F(h.HoldUntil)}, không cần kể lại";
    }
}

public record HoldInfo(DateTimeOffset DetectedAt, DateTimeOffset HoldUntil, string ScenarioType, string SummarySnapshot);
