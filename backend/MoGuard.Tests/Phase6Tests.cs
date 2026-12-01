using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Tests;

// Real /score logic (the mock), but chat and verification answers are set by the test.
public class ScriptedEngine : IRiskEngineClient
{
    readonly MockRiskEngineClient _mock = new();
    public Func<VerifyAnalyzeRequest, VerifyAnalyzeResponse>? Verify;
    public VerifyAnalyzeRequest? LastVerify;
    public ScoreRequest? LastScore;

    public Task<ScoreResponse> ScoreAsync(ScoreRequest request, CancellationToken ct = default)
    {
        LastScore = request;
        return _mock.ScoreAsync(request, ct);
    }

    public Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest request, CancellationToken ct = default) => _mock.SuggestThresholdsAsync(request, ct);

    public Task<ChatAnalyzeResponse> AnalyzeChatAsync(ChatAnalyzeRequest r, CancellationToken ct = default)
    {
        if (r.Text?.Contains("boom") == true) throw new InvalidOperationException("engine down");
        return Task.FromResult(r.Text?.Contains("cong an") == true
            ? new ChatAnalyzeResponse(true, [new("AUTHORITY_IMPERSONATION", "Toi la can bo cong an")], "Co dau hieu gia danh cong an.")
            : new ChatAnalyzeResponse(false, [], "Chua thay dau hieu ro rang."));
    }

    public Task<System.Text.Json.JsonElement> EvaluationAsync(CancellationToken ct = default) => _mock.EvaluationAsync(ct);

    public Task<VerifyPromptsResponse> VerifyPromptsAsync(VerifyPromptsRequest r, CancellationToken ct = default) =>
        r.Purpose == "OTHER" ? throw new TimeoutException() : _mock.VerifyPromptsAsync(r, ct);

    public Task<VerifyAnalyzeResponse> VerifyAnalyzeAsync(VerifyAnalyzeRequest r, CancellationToken ct = default)
    {
        LastVerify = r;
        return Verify is null ? _mock.VerifyAnalyzeAsync(r, ct) : Task.FromResult(Verify(r));
    }
}

public class ScriptedApp : TestApp
{
    public readonly ScriptedEngine Engine = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IRiskEngineClient>(Engine)));
    }
}

public class Phase6Tests(ScriptedApp app) : IClassFixture<ScriptedApp>
{
    const string ScamJob = "B:TCB:999902458812", ScamPolice = "B:VCB:999901236789";
    const string LongStory = "Co chi tren Facebook nhan em lam cong tac vien, bao nap hai trieu moi nhan duoc nhiem vu";

    static VerifyAnalyzeResponse Answer(string verdict, string outcome, bool hold = false, string scenario = "NONE", string relation = "STRANGER") =>
        new(verdict, scenario, [new("UPFRONT_PAYMENT", "phai nap hai trieu")], "Nguoi dung ke duoc nhan viec online va phai nap tien.", outcome, hold,
            verdict == "SCAM_LIKELY", ["Cau chuyen khop kich ban"], new("ONLINE_JOB", relation, false, scenario), ["BR-37"], "test-0.1");

    static Task<(HttpResponseMessage Res, JsonElement Body)> Chat(HttpClient c, Guid session, string text, bool consent = true) =>
        Post(c, $"/v1/transfer-sessions/{session}/chat-checks", new MultipartFormDataContent { { new StringContent(text), "text" }, { new StringContent(consent ? "true" : "false"), "consent" } });

    static async Task<(HttpResponseMessage, JsonElement)> Post(HttpClient c, string url, HttpContent content)
    {
        var r = await c.PostAsync(url, content);
        return (r, await TransferTests.Json(r));
    }

    static async Task<Guid> Session(HttpClient c) => (await TransferTests.Json(await c.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();

    static async Task<JsonElement> WaitChat(HttpClient c, Guid id)
    {
        for (var i = 0; i < 50; i++)
        {
            var b = await TransferTests.Json(await c.GetAsync($"/v1/chat-checks/{id}"));
            if (b.GetProperty("status").GetString() != "PROCESSING") return b;
            await Task.Delay(100);
        }
        throw new TimeoutException("chat check did not finish");
    }

    // ---- chat checks (TC-CHAT) ----

    [Fact]
    public async Task Chat_check_runs_in_the_background_and_its_signals_reach_the_next_assessment()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var session = await Session(lan);
        var (res, body) = await Chat(lan, session, "Toi la can bo cong an, chuyen tien ngay");
        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Equal("PROCESSING", body.GetProperty("status").GetString());
        Assert.InRange(body.GetProperty("remainingToday").GetInt32(), 0, 9);

        var done = await WaitChat(lan, body.GetProperty("chatCheckId").GetGuid());
        Assert.Equal("DONE", done.GetProperty("status").GetString());
        Assert.True(done.GetProperty("hasScamSignals").GetBoolean());
        Assert.Equal("AUTHORITY_IMPERSONATION", done.GetProperty("signals")[0].GetProperty("type").GetString());

        await lan.PostAsJsonAsync($"/v1/transfer-sessions/{session}/preview", new { recipientKey = ScamJob, amount = 1_000_000 });
        Assert.Contains(app.Engine.LastScore!.ChatSignals, s => s.Type == "AUTHORITY_IMPERSONATION"); // FR-CHAT-05
    }

    [Fact]
    public async Task Chat_check_rejects_missing_consent_both_inputs_too_many_images_and_oversized_text()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var session = await Session(lan);
        await TransferTests.AssertError(((await Chat(lan, session, "xin chao", consent: false)).Res), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        await TransferTests.AssertError((await Chat(lan, session, new string('a', 5001))).Res, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var four = new MultipartFormDataContent { { new StringContent("true"), "consent" } };
        for (var i = 0; i < 4; i++) four.Add(new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new("image/png") } }, "images", $"{i}.png");
        await TransferTests.AssertError((await Post(lan, $"/v1/transfer-sessions/{session}/chat-checks", four)).Item1, (HttpStatusCode)422, "CHAT_TOO_MANY_IMAGES");

        var both = new MultipartFormDataContent { { new StringContent("true"), "consent" }, { new StringContent("abc"), "text" } };
        both.Add(new ByteArrayContent([1]) { Headers = { ContentType = new("image/png") } }, "images", "a.png");
        await TransferTests.AssertError((await Post(lan, $"/v1/transfer-sessions/{session}/chat-checks", both)).Item1, HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        var big = new MultipartFormDataContent { { new StringContent("true"), "consent" } };
        big.Add(new ByteArrayContent(new byte[5 * 1024 * 1024 + 1]) { Headers = { ContentType = new("image/png") } }, "images", "big.png");
        await TransferTests.AssertError((await Post(lan, $"/v1/transfer-sessions/{session}/chat-checks", big)).Item1, HttpStatusCode.RequestEntityTooLarge, "FILE_TOO_LARGE");
    }

    [Fact]
    public async Task Chat_check_failure_is_FAILED_and_keeps_the_allowance_used_then_the_daily_limit_is_429()
    {
        var hoa = await TransferTests.As(app, "0900000003");
        var session = await Session(hoa);
        var (_, body) = await Chat(hoa, session, "boom");
        Assert.Equal("FAILED", (await WaitChat(hoa, body.GetProperty("chatCheckId").GetGuid())).GetProperty("status").GetString()); // TC-CHAT-07

        var left = body.GetProperty("remainingToday").GetInt32();
        for (var i = 0; i < left; i++) Assert.Equal(HttpStatusCode.Accepted, (await Chat(hoa, session, "xin chao")).Res.StatusCode);
        await TransferTests.AssertError((await Chat(hoa, session, "xin chao")).Res, (HttpStatusCode)429, "CHAT_DAILY_LIMIT");
    }

    // ---- AI verification (TC-VER) ----

    [Fact]
    public async Task Verification_start_gives_prompts_and_falls_back_to_default_prompts_when_the_engine_is_late()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lan, ScamJob, 3_000_000);
        Assert.Equal("AI_VERIFY", body.GetProperty("decision").GetString());
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString());
        Assert.Equal("VERIFY", body.GetProperty("nextAction").GetString());
        var id = body.GetProperty("transactionId").GetGuid();

        var ok = await TransferTests.Json(await lan.PostAsJsonAsync($"/v1/transactions/{id}/verification/start", new { purpose = "ONLINE_JOB" }));
        Assert.Equal("G1", ok.GetProperty("prompts")[0].GetProperty("id").GetString());
        var late = await TransferTests.Json(await lan.PostAsJsonAsync($"/v1/transactions/{id}/verification/start", new { purpose = "OTHER" })); // the engine times out
        Assert.Equal(3, late.GetProperty("prompts").GetArrayLength());
        await TransferTests.AssertError(await lan.PostAsJsonAsync($"/v1/transactions/{id}/verification/start", new { purpose = "NOPE" }), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Plausible_story_lowers_AI_VERIFY_to_WARN_then_PIN_completes_and_the_features_are_remembered()
    {
        app.Engine.Verify = _ => Answer("PLAUSIBLE", "WARN", relation: "SUPPLIER");
        var lan = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lan, ScamJob, 3_000_000);
        var id = body.GetProperty("transactionId").GetGuid();
        await lan.PostAsJsonAsync($"/v1/transactions/{id}/verification/start", new { purpose = "GOODS" });

        var (res, story) = await TransferTests.Story(lan, id, LongStory);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("LLM", story.GetProperty("verdictSource").GetString());
        Assert.Equal("WARN", story.GetProperty("outcome").GetString());
        Assert.Equal("DRAFT", story.GetProperty("status").GetString());
        Assert.Equal("CONFIRM_WARNING", story.GetProperty("nextAction").GetString());
        Assert.Equal(JsonValueKind.Null, story.GetProperty("guardianRequest").ValueKind);
        Assert.NotEmpty(app.Engine.LastVerify!.Memories); // the seed memories of LAN are sent (Data Model 5)
        Assert.Contains(app.Engine.LastVerify.Memories, m => m.RecipientKey == "W:0900000002");

        await TransferTests.AssertError((await TransferTests.Story(lan, id, LongStory)).Res, HttpStatusCode.Conflict, "STORY_ALREADY_SUBMITTED"); // BR-38
        Assert.Equal(HttpStatusCode.OK, (await lan.PostAsync($"/v1/transactions/{id}/proceed", null)).StatusCode);
        var paid = await Flow.Confirm(lan, id, "111111");
        Assert.Equal("COMPLETED", (await TransferTests.Json(paid)).GetProperty("status").GetString());

        await app.WithDbAsync(async db =>
        {
            var m = await db.ContextMemories.SingleAsync(x => x.SourceTransactionId == id); // BR-40
            Assert.Equal(("SUPPLIER", "ONLINE_JOB", ScamJob), (m.Relation, m.Purpose, m.RecipientKey));
            var v = await db.Verifications.SingleAsync(x => x.TransactionId == id);
            Assert.Equal(("PLAUSIBLE", "DONE", "WARN"), (v.Verdict, v.Status, v.Outcome));
            Assert.Equal(LongStory.Length, v.StoryLength);
            Assert.Contains(await db.Assessments.Where(a => a.TransactionId == id).Select(a => a.Kind).ToListAsync(), k => k == "VERIFY_RESULT");
        });
    }

    [Fact]
    public async Task Plausible_never_lowers_GUARDIAN_REQUIRED_even_if_the_engine_says_WARN()
    {
        app.Engine.Verify = _ => Answer("PLAUSIBLE", "WARN"); // a faulty answer: BR-06 must still hold
        var lan = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lan, ScamPolice, 50_000_000, "chuyen tien");
        Assert.Equal("GUARDIAN_REQUIRED", body.GetProperty("decision").GetString());
        var (_, story) = await TransferTests.Story(lan, body.GetProperty("transactionId").GetGuid(), LongStory);
        Assert.Equal("GUARDIAN_REQUIRED", story.GetProperty("outcome").GetString());
        Assert.Equal("GUARDIAN_PENDING", story.GetProperty("status").GetString());
        Assert.False(story.GetProperty("aiHold").GetBoolean());
    }

    [Fact]
    public async Task Scam_likely_holds_the_transfer_hides_self_confirm_and_holds_the_next_one_to_the_same_account()
    {
        app.Engine.Verify = _ => Answer("SCAM_LIKELY", "GUARDIAN_REQUIRED", hold: true, scenario: "ONLINE_JOB");
        var user = await Flow.Protected(app); // thresholds 5M / 20M, guardians Khang and Hoa
        var (_, first) = await TransferTests.Submit(user, ScamJob, 6_000_000);
        var id = first.GetProperty("transactionId").GetGuid();
        var (_, story) = await TransferTests.Story(user, id, LongStory);
        Assert.Equal("SCAM_LIKELY", story.GetProperty("verdict").GetString());
        Assert.True(story.GetProperty("aiHold").GetBoolean());
        Assert.True(story.GetProperty("redWarning").GetBoolean());
        Assert.Equal("WAIT_GUARDIAN", story.GetProperty("nextAction").GetString());

        // FR-GRD-04: the guardian sees the AI summary and the hold, not the story.
        var request = story.GetProperty("guardianRequest").GetProperty("requestId").GetGuid();
        var seen = await TransferTests.Json(await (await TransferTests.As(app, "0900000002")).GetAsync($"/v1/guardian-requests/{request}"));
        Assert.True(seen.GetProperty("aiHold").GetBoolean());
        Assert.Equal("ONLINE_JOB", seen.GetProperty("aiSummary").GetProperty("scenarioType").GetString());
        Assert.DoesNotContain(LongStory, seen.ToString());

        var self = await Flow.Confirm(user, id, "123456", "self-confirm"); // BR-39
        await TransferTests.AssertError(self, HttpStatusCode.Conflict, "AI_HOLD_ACTIVE");
        Assert.True((await Flow.TxState(user, id)).GetProperty("aiHold").GetBoolean());

        // Cancel, then try the same account again with another amount: held at once, no story (BR-39, FR-GRD-18).
        await user.PostAsync($"/v1/transactions/{id}/cancel", null);
        var previewSession = await Session(user); // the cancelled attempt closed the first session
        var preview = await TransferTests.Json(await user.PostAsJsonAsync($"/v1/transfer-sessions/{previewSession}/preview", new { recipientKey = ScamJob, amount = 7_000_000 }));
        Assert.Equal(JsonValueKind.Object, preview.GetProperty("aiHoldCarryOver").ValueKind);
        Assert.Contains("tạm giữ", preview.GetProperty("hint").GetString());

        var (_, second) = await TransferTests.Submit(user, ScamJob, 7_000_000);
        Assert.Equal("GUARDIAN_PENDING", second.GetProperty("status").GetString());
        Assert.True(second.GetProperty("aiHold").GetBoolean());
        Assert.Equal("WAIT_GUARDIAN", second.GetProperty("nextAction").GetString());
        var secondId = second.GetProperty("transactionId").GetGuid();
        await app.WithDbAsync(async db => Assert.Equal("CARRY_OVER", (await db.Transactions.SingleAsync(t => t.Id == secondId)).AiHoldSource));

        // A guardian approval is the only way through, and a held verdict leaves no memory (BR-40).
        var request2 = second.GetProperty("guardianRequest").GetProperty("requestId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Flow.Decide(await TransferTests.As(app, "0900000002"), request2, "APPROVE")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Flow.Confirm(user, secondId, "123456")).StatusCode);
        await app.WithDbAsync(async db => Assert.Empty(await db.ContextMemories.Where(m => m.SourceTransactionId == secondId || m.SourceTransactionId == id).ToListAsync()));
    }

    [Fact]
    public async Task Fallbacks_give_UNCERTAIN_to_the_guardians_without_a_hold()
    {
        var user = await Flow.Protected(app);
        // Too short (BR-38): the engine is not called.
        app.Engine.LastVerify = null;
        var (_, a) = await TransferTests.Submit(user, ScamJob, 6_000_000);
        var (_, short1) = await TransferTests.Story(user, a.GetProperty("transactionId").GetGuid(), "  ngan  ");
        Assert.Equal(("UNCERTAIN", "FALLBACK_TOO_SHORT", "GUARDIAN_REQUIRED", false),
            (short1.GetProperty("verdict").GetString(), short1.GetProperty("verdictSource").GetString(), short1.GetProperty("outcome").GetString(), short1.GetProperty("aiHold").GetBoolean()));
        Assert.Null(app.Engine.LastVerify);
        Assert.Equal("GUARDIAN_PENDING", short1.GetProperty("status").GetString());

        // Engine error, on a transfer in another session once the first is cancelled (BR-16).
        await user.PostAsync($"/v1/transactions/{a.GetProperty("transactionId").GetGuid()}/cancel", null);
        app.Engine.Verify = _ => throw new InvalidOperationException("llm down");
        var (_, b) = await TransferTests.Submit(user, ScamJob, 7_000_000);
        var (_, err) = await TransferTests.Story(user, b.GetProperty("transactionId").GetGuid(), LongStory);
        Assert.Equal("FALLBACK_ERROR", err.GetProperty("verdictSource").GetString());
        Assert.Equal("GUARDIAN_PENDING", err.GetProperty("status").GetString());

        await user.PostAsync($"/v1/transactions/{b.GetProperty("transactionId").GetGuid()}/cancel", null);
        app.Engine.Verify = _ => throw new TimeoutException();
        var (_, c) = await TransferTests.Submit(user, ScamJob, 8_000_000);
        var (_, timeout) = await TransferTests.Story(user, c.GetProperty("transactionId").GetGuid(), LongStory);
        Assert.Equal("FALLBACK_TIMEOUT", timeout.GetProperty("verdictSource").GetString());
    }

    [Fact]
    public async Task Story_needs_consent_and_content_and_cancelling_while_verifying_cancels_the_verification()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lan, ScamJob, 3_000_000);
        var id = body.GetProperty("transactionId").GetGuid();
        var noConsent = new MultipartFormDataContent { { new StringContent(LongStory), "text" }, { new StringContent("false"), "consent" } };
        await TransferTests.AssertError(await lan.PostAsync($"/v1/transactions/{id}/verification/story", noConsent), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
        var empty = new MultipartFormDataContent { { new StringContent("true"), "consent" } };
        await TransferTests.AssertError(await lan.PostAsync($"/v1/transactions/{id}/verification/story", empty), HttpStatusCode.BadRequest, "VALIDATION_ERROR");

        Assert.Equal("CANCELLED", (await TransferTests.Json(await lan.PostAsync($"/v1/transactions/{id}/cancel", null))).GetProperty("status").GetString()); // FR-VER-09
        await app.WithDbAsync(async db => Assert.Equal("CANCELLED", (await db.Verifications.SingleAsync(v => v.TransactionId == id)).Status));
        await TransferTests.AssertError((await TransferTests.Story(lan, id, LongStory)).Res, HttpStatusCode.Conflict, "INVALID_STATE");
    }

    [Fact]
    public async Task Config_has_story_limits_and_enable_needs_acknowledged()
    {
        var cfg = await TransferTests.Json(await app.CreateClient().GetAsync("/v1/config"));
        Assert.Equal(30, cfg.GetProperty("storyMinChars").GetInt32());
        Assert.Equal(24, cfg.GetProperty("aiHoldCarryOverHours").GetInt32());
        Assert.Equal(3, cfg.GetProperty("defaultStoryPrompts").GetArrayLength());

        var user = await Flow.Protected(app);
        var again = await user.PostAsJsonAsync("/v1/protection/enable", new { thresholdUnusual = 5_000_000, thresholdGuardian = 20_000_000, waitMinutes = 60 });
        await TransferTests.AssertError(again, HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }
}
