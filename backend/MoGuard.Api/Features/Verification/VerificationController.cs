using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Ai;
using MoGuard.Api.Common.Audit;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using MoGuard.Api.Features.ChatChecks;
using MoGuard.Api.RiskEngine;
using VerificationRow = MoGuard.Api.Common.Persistence.Verification;

namespace MoGuard.Api.Features.Verification;

public record StartInput(string Purpose);

public class StoryForm
{
    public string? Text { get; set; }
    public List<IFormFile>? Images { get; set; }
    public bool Consent { get; set; }
}

// AI verification (API Contract 3.7, SRS 3.4, BR-37 to BR-40). The story and images exist only in memory until the engine answers (BR-34).
[ApiController]
[Authorize]
public class VerificationController(AppDbContext db, IRiskEngineClient engine, IClock clock, IConfiguration config) : ControllerBase
{
    static readonly string[] Purposes = ["GOODS", "FAMILY", "DEPOSIT_SERVICE", "INVESTMENT", "GOVERNMENT", "ONLINE_JOB", "OTHER"];
    static readonly string[] Verdicts = ["PLAUSIBLE", "UNCERTAIN", "SCAM_LIKELY"];
    static readonly string[] Outcomes = ["WARN", "GUARDIAN_REQUIRED"];

    [HttpPost("/v1/transactions/{id:guid}/verification/start")]
    public async Task<IActionResult> Start(Guid id, StartInput req, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        if (!Purposes.Contains(req.Purpose)) throw new ApiException("VALIDATION_ERROR", 400, "Mục đích không hợp lệ.");
        var (_, v) = await FindVerifying(id, me, ct);
        if (v.SubmittedAt is not null) throw StoryAlready();

        v.Purpose = req.Purpose;
        await db.SaveChangesAsync(ct);
        List<StoryPrompt> prompts;
        try { prompts = (await engine.VerifyPromptsAsync(new VerifyPromptsRequest(req.Purpose), ct)).Prompts; }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            prompts = AiRules.DefaultStoryPrompts.Select((t, i) => new StoryPrompt($"G{i + 1}", t)).ToList(); // API Contract 3.7
        }
        return Ok(new { prompts, remainingToday = await db.RemainingTodayAsync(me, clock.UtcNow, ct) });
    }

    [HttpPost("/v1/transactions/{id:guid}/verification/story")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Story(Guid id, [FromForm] StoryForm form, CancellationToken ct)
    {
        var me = User.CurrentUserId();
        var text = form.Text?.Trim();
        var files = form.Images ?? [];
        if (!form.Consent) throw new ApiException("VALIDATION_ERROR", 400, "Bạn cần đồng ý cho AI đọc nội dung này (consent phải là true).");
        if (string.IsNullOrEmpty(text) && files.Count == 0) throw new ApiException("VALIDATION_ERROR", 400, "Hãy kể lại tình huống bằng chữ hoặc gửi ảnh đoạn chat.");
        if (text is { Length: > AiRules.MaxChars }) throw new ApiException("VALIDATION_ERROR", 400, $"Câu chuyện tối đa {AiRules.MaxChars} ký tự.");
        var images = await ImageUploads.ReadAsync(files, ct);

        // Step 1-2: claim the single submission under the sender lock, then work outside it (the engine may take 15 seconds).
        Transaction tx;
        VerificationRow v;
        string? fallback = null;
        ScoreSnapshot snap;
        await using (var lockTx = await db.LockUserAsync(me, ct))
        {
            (tx, v) = await FindVerifying(id, me, ct);
            if (v.SubmittedAt is not null) throw StoryAlready();
            var now = clock.UtcNow;
            if (await db.RemainingTodayAsync(me, now, ct) <= 0) fallback = "FALLBACK_LIMIT";
            else if (images.Count == 0 && text!.Length < AiRules.StoryMinChars) fallback = "FALLBACK_TOO_SHORT";
            v.SubmittedAt = now;
            v.Status = "PROCESSING";
            v.InputType = images.Count == 0 ? "TEXT" : string.IsNullOrEmpty(text) ? "IMAGE" : "TEXT_IMAGE";
            v.ImageCount = images.Count;
            v.StoryLength = text?.Length ?? 0;
            v.Purpose ??= "OTHER";
            snap = await LoadScoreAsync(tx, ct);
            await db.SaveChangesAsync(ct);
            if (lockTx is not null) await lockTx.CommitAsync(ct);
        }

        // Step 3-4: ask the engine, then let go of the story and the images.
        VerifyAnalyzeResponse? answer = null;
        var timer = Stopwatch.StartNew();
        if (fallback is null)
        {
            try
            {
                var request = await BuildRequestAsync(tx, v.Purpose!, text, images, snap, ct);
                answer = await engine.VerifyAnalyzeAsync(request, ct);
                if (!Verdicts.Contains(answer.Verdict) || !Outcomes.Contains(answer.Outcome)) { answer = null; fallback = "FALLBACK_ERROR"; }
            }
            catch (TimeoutException) { fallback = "FALLBACK_TIMEOUT"; }
            catch (Exception) when (!ct.IsCancellationRequested) { fallback = "FALLBACK_ERROR"; }
        }
        text = null;
        images.Clear();

        // Step 5-6: apply the result under the lock again.
        await using var dbTx = await db.LockUserAsync(me, ct);
        db.ChangeTracker.Clear();
        (tx, v) = await FindVerifying(id, me, ct, allowProcessing: true);
        var r = Resolve(answer, fallback, snap);
        v.Status = "DONE";
        v.CompletedAt = clock.UtcNow;
        v.Verdict = r.Verdict;
        v.VerdictSource = r.Source;
        v.ScenarioType = r.ScenarioType;
        v.Signals = JsonSerializer.Serialize(r.Signals, JsonSerializerOptions.Web);
        v.GuardianSummary = r.Summary;
        v.Outcome = r.Outcome;
        v.AiHold = r.AiHold;
        v.MemoryFeatures = r.Memory is null ? null : JsonSerializer.Serialize(r.Memory, JsonSerializerOptions.Web);
        db.Assessments.Add(new Assessment
        {
            TransactionId = tx.Id, Kind = "VERIFY_RESULT", Mode = "SAFE", Decision = r.Outcome, Familiarity = snap.Familiarity,
            ComparedAmount = snap.ComparedAmount, ThresholdUnusual = snap.Settings.ThresholdUnusual, ThresholdGuardian = snap.Settings.ThresholdGuardian,
            Signals = v.Signals, RulesApplied = JsonSerializer.Serialize(r.Rules), Reasons = JsonSerializer.Serialize(r.Reasons),
            HasRedWarning = r.RedWarning, EngineLatencyMs = answer is null ? null : (int)timer.ElapsedMilliseconds,
        });
        db.Log(me, "VERIFICATION_DONE", "TRANSACTION", tx.Id, new { r.Verdict, r.Source, r.Outcome, r.AiHold });

        if (r.Outcome == "GUARDIAN_REQUIRED")
        {
            var other = await db.Transactions.Where(t => t.SenderUserId == me && t.Status == "GUARDIAN_PENDING" && t.Id != tx.Id)
                .Select(t => (Guid?)t.Id).FirstOrDefaultAsync(ct);
            if (other is not null)
            {
                // BR-16, FR-GRD-14: the transaction stays VERIFYING so the user can wait or cancel; the story is not asked again.
                await db.SaveChangesAsync(ct);
                if (dbTx is not null) await dbTx.CommitAsync(ct);
                throw new ApiException("GUARDIAN_PENDING_EXISTS", 409, "Bạn đang có một giao dịch chờ người thân xác nhận.", new { transactionId = other });
            }
        }

        tx.ApplyVerification(r.Outcome, r.AiHold);
        var chat = await db.ChatSignalsAsync(tx.SessionId!.Value, ct);
        var guardianRequest = tx.Status == "GUARDIAN_PENDING"
            ? await db.OpenGuardianRequestAsync(tx, 1, clock.UtcNow, config.GetValue<bool>("DEMO_MODE"), null, ct,
                chat.Count > 0 ? JsonSerializer.Serialize(chat, JsonSerializerOptions.Web) : null,
                AiRules.SummarySnapshot(r.Summary, r.ScenarioType, v.Signals))
            : null;
        await db.SaveChangesAsync(ct);
        if (dbTx is not null) await dbTx.CommitAsync(ct);
        return Ok(new
        {
            verdict = r.Verdict, verdictSource = r.Source, scenarioType = r.ScenarioType, signals = r.Signals, outcome = r.Outcome,
            aiHold = r.AiHold, redWarning = r.RedWarning, status = tx.Status, reasons = r.Reasons,
            nextAction = tx.Status == "GUARDIAN_PENDING" ? "WAIT_GUARDIAN" : "CONFIRM_WARNING",
            guardianRequest = guardianRequest is null ? null : await db.RequestViewAsync(guardianRequest, ct),
        });
    }

    record Resolved(string Verdict, string Source, string ScenarioType, List<ChatSignal> Signals, string Summary, string Outcome, bool AiHold,
        bool RedWarning, List<string> Reasons, List<string> Rules, MemoryFeatures? Memory);

    // SRS 5.1. The engine's answer is used as it is, with the guards that BR-06 makes absolute: GUARDIAN_REQUIRED is never lowered,
    // and WARN needs a PLAUSIBLE verdict. A fallback means UNCERTAIN: guardians, no hold (BR-38).
    static Resolved Resolve(VerifyAnalyzeResponse? a, string? fallback, ScoreSnapshot snap)
    {
        if (a is null)
        {
            var reason = fallback switch
            {
                "FALLBACK_LIMIT" => "Bạn đã dùng hết lượt nhờ AI đọc trong hôm nay, nên giao dịch cần người thân xác nhận",
                "FALLBACK_TOO_SHORT" => "Câu chuyện quá ngắn để AI kết luận, nên giao dịch cần người thân xác nhận",
                _ => "Hệ thống chưa đọc được câu chuyện, nên giao dịch cần người thân xác nhận",
            };
            return new("UNCERTAIN", fallback!, "NONE", [], "MoGuard AI chưa đưa ra được kết luận về câu chuyện này.", AiRules.FallbackOutcome, false,
                snap.RedWarning, [reason], ["BR-37", "BR-38"], null);
        }
        var outcome = a.Outcome;
        if (outcome == "WARN" && (snap.Decision == "GUARDIAN_REQUIRED" || a.Verdict != "PLAUSIBLE")) outcome = "GUARDIAN_REQUIRED";
        var hold = outcome == "GUARDIAN_REQUIRED" && (a.AiHold || a.Verdict == "SCAM_LIKELY");
        return new(a.Verdict, "LLM", a.ScenarioType, a.Signals.Select(s => new ChatSignal(s.Type, Cut(s.Quote, 120))).ToList(), Cut(a.GuardianSummary, 1000),
            outcome, hold, a.RedWarning || a.Verdict == "SCAM_LIKELY", a.Reasons.Take(2).ToList(), a.RulesApplied, a.MemoryFeatures);
    }

    static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    record ScoreSnapshot(string Decision, string Familiarity, long ComparedAmount, bool RedWarning, List<ScoreSignal> Signals, ScoreSettings Settings);

    async Task<ScoreSnapshot> LoadScoreAsync(Transaction tx, CancellationToken ct)
    {
        var a = await db.Assessments.Where(x => x.TransactionId == tx.Id && x.Kind != "VERIFY_RESULT").OrderByDescending(x => x.CreatedAt).FirstAsync(ct);
        var s = await db.ProtectionSettings.FirstAsync(p => p.UserId == tx.SenderUserId, ct);
        return new(a.Decision, a.Familiarity ?? "NEW", a.ComparedAmount, a.HasRedWarning,
            JsonSerializer.Deserialize<List<ScoreSignal>>(a.Signals, JsonSerializerOptions.Web) ?? [],
            new ScoreSettings(s.ThresholdUnusual, s.ThresholdGuardian, s.ThresholdSource, s.UsualAmountAnswer));
    }

    async Task<VerifyAnalyzeRequest> BuildRequestAsync(Transaction tx, string purpose, string? text, List<ChatImage> images, ScoreSnapshot snap, CancellationToken ct)
    {
        var me = tx.SenderUserId!.Value;
        var now = clock.UtcNow;
        var user = await db.Users.FirstAsync(u => u.Id == me, ct);
        var memories = (await db.ContextMemories.Where(m => m.UserId == me).OrderByDescending(m => m.CreatedAt).Take(50).ToListAsync(ct))
            .Select(m => new VerifyMemory(m.RecipientKey, m.Purpose, m.Relation, m.IsRecurring, m.ScenarioType)).ToList();
        return new VerifyAnalyzeRequest(Guid.NewGuid(), purpose, new Story(text, images),
            new ScoreUser(UserRules.AgeYears(user.DateOfBirth, now), (int)(now - user.AccountOpenedAt).TotalDays), snap.Settings,
            new ScoreTransaction(tx.RecipientKey, tx.RecipientType, tx.Amount, tx.Note, tx.CreatedAt), await db.ScoreHistoryAsync(me, now, ct), memories,
            new VerifyScore(snap.Decision, snap.Familiarity, snap.ComparedAmount, snap.RedWarning, snap.Signals),
            await db.ChatSignalsAsync(tx.SessionId!.Value, ct));
    }

    // allowProcessing: the story is being processed, so its row is PROCESSING and the transaction is still VERIFYING.
    async Task<(Transaction, VerificationRow)> FindVerifying(Guid id, Guid me, CancellationToken ct, bool allowProcessing = false)
    {
        var tx = await db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.SenderUserId == me, ct)
            ?? throw new ApiException("NOT_FOUND", 404, "Không tìm thấy giao dịch.");
        var v = await db.Verifications.FirstOrDefaultAsync(x => x.TransactionId == id, ct)
            ?? throw new ApiException("INVALID_STATE", 409, "Giao dịch này không qua bước AI xác minh.", new { currentStatus = tx.Status });
        // A second story is reported as such even after the first one moved the transaction on (BR-38).
        if (!allowProcessing && v.SubmittedAt is not null) throw StoryAlready();
        if (tx.Status != "VERIFYING")
            throw new ApiException("INVALID_STATE", 409, "Thao tác không hợp lệ với trạng thái hiện tại của giao dịch.", new { currentStatus = tx.Status });
        return (tx, v);
    }

    static ApiException StoryAlready() => new("STORY_ALREADY_SUBMITTED", 409, "Bạn đã gửi câu chuyện cho giao dịch này, không kể bổ sung được.");
}
