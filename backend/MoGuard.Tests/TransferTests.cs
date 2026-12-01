using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Recipients;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Tests;

// Persona thresholds here are the age defaults: TU 5M / 20M (base layer), LAN 2M / 10M and BAO 1M / 5M (safe mode).
public class TransferTests : IClassFixture<TestApp>
{
    const string Khang = "W:0900000002", Supplier = "B:VPB:999906987150", ScamPolice = "B:VCB:999901236789", ScamJob = "B:TCB:999902458812";
    readonly TestApp _app;

    public TransferTests(TestApp app) => _app = app;

    internal static async Task<HttpClient> As(TestApp app, string phone)
    {
        await app.SeedAsync();
        var c = app.CreateClient();
        var r = await c.PostAsJsonAsync("/v1/auth/login", new { phone, pin = "111111" });
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await Json(r)).GetProperty("token").GetString());
        return c;
    }

    internal static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    internal static async Task<(Guid Session, JsonElement Body)> Submit(HttpClient c, string key, long amount, string? note = null)
    {
        var session = (await Json(await c.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();
        var r = await c.PostAsJsonAsync($"/v1/transfer-sessions/{session}/submit", new { recipientKey = key, amount, note });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (session, await Json(r));
    }


    // Tells a short story (below 30 characters, no images): the BR-38 fallback gives UNCERTAIN, so a GUARDIAN_REQUIRED transfer goes
    // to the guardians without calling the engine.
    internal static async Task<(HttpResponseMessage Res, JsonElement Body)> Story(HttpClient c, Guid tx, string text = "ngan", params (string Name, byte[] Data, string Type)[] images)
    {
        var form = new MultipartFormDataContent { { new StringContent(text), "text" }, { new StringContent("true"), "consent" } };
        foreach (var (name, data, type) in images)
        {
            var part = new ByteArrayContent(data);
            part.Headers.ContentType = new MediaTypeHeaderValue(type);
            form.Add(part, "images", name);
        }
        var r = await c.PostAsync($"/v1/transactions/{tx}/verification/story", form);
        return (r, await Json(r));
    }

    // Submit, then the fallback story: the transfer ends in GUARDIAN_PENDING.
    internal static async Task<(Guid Session, Guid Tx, JsonElement Body)> SubmitToGuardians(HttpClient c, string key, long amount, string? note = null)
    {
        var (session, body) = await Submit(c, key, amount, note);
        var tx = body.GetProperty("transactionId").GetGuid();
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString());
        var (r, story) = await Story(c, tx);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (session, tx, story);
    }
    static async Task<long> Balance(HttpClient c) => (await Json(await c.GetAsync("/v1/me"))).GetProperty("balance").GetInt64();

    static Task<HttpResponseMessage> Confirm(HttpClient c, string txId, string pin = "111111", string? key = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/v1/transactions/{txId}/confirm") { Content = JsonContent.Create(new { pin }) };
        if (key != "") req.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return c.SendAsync(req);
    }

    internal static async Task AssertError(HttpResponseMessage r, HttpStatusCode status, string code)
    {
        Assert.Equal(status, r.StatusCode);
        Assert.Equal(code, (await Json(r)).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Small_transfer_to_new_recipient_is_allowed_and_confirmed_with_pin()
    {
        var tu = await As(_app, "0900000007");
        var khang = await As(_app, "0900000002");
        var (tuBefore, khangBefore) = (await Balance(tu), await Balance(khang));

        var (session, body) = await Submit(tu, Khang, 1_000_000, "tien an");
        Assert.Equal("ALLOW", body.GetProperty("decision").GetString());
        Assert.Equal("AWAITING_PIN", body.GetProperty("status").GetString());
        Assert.Equal("ENTER_PIN", body.GetProperty("nextAction").GetString());

        var done = await Confirm(tu, body.GetProperty("transactionId").GetString()!);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal(tuBefore - 1_000_000, (await Json(done)).GetProperty("balance").GetInt64());
        Assert.Equal(khangBefore + 1_000_000, await Balance(khang));
        Assert.NotEqual(session, Guid.Empty);
    }

    [Fact]
    public async Task Confirm_replay_with_same_key_debits_once()
    {
        var tu = await As(_app, "0900000007");
        var before = await Balance(tu);
        var (_, body) = await Submit(tu, Khang, 500_000);
        var id = body.GetProperty("transactionId").GetString()!;
        var key = Guid.NewGuid().ToString();

        var first = await Json(await Confirm(tu, id, key: key));
        var second = await Json(await Confirm(tu, id, key: key));
        Assert.Equal(first.GetProperty("balance").GetInt64(), second.GetProperty("balance").GetInt64());
        Assert.Equal(before - 500_000, await Balance(tu));
    }

    [Fact]
    public async Task Confirm_with_wrong_pin_is_422_and_without_key_is_400()
    {
        var tu = await As(_app, "0900000007");
        var (_, body) = await Submit(tu, Khang, 100_000);
        var id = body.GetProperty("transactionId").GetString()!;
        await AssertError(await Confirm(tu, id, pin: "000000"), HttpStatusCode.UnprocessableEntity, "INVALID_PIN");
        await AssertError(await Confirm(tu, id, key: ""), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }

    [Fact]
    public async Task Base_layer_shows_warn_and_needs_proceed_before_pin()
    {
        var tu = await As(_app, "0900000007");
        var (_, body) = await Submit(tu, Supplier, 15_000_000); // NEW, between TU thresholds 12.7M and 57.9M: AI_VERIFY, shown as WARN in base layer
        Assert.Equal("WARN", body.GetProperty("decision").GetString());
        Assert.Equal("DRAFT", body.GetProperty("status").GetString());
        Assert.Equal("CONFIRM_WARNING", body.GetProperty("nextAction").GetString());
        Assert.InRange(body.GetProperty("reasons").GetArrayLength(), 1, 2);

        var id = body.GetProperty("transactionId").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await tu.PostAsync($"/v1/transactions/{id}/proceed", null)).StatusCode);
        await AssertError(await tu.PostAsync($"/v1/transactions/{id}/proceed", null), HttpStatusCode.Conflict, "INVALID_STATE");
    }

    [Fact]
    public async Task Confirm_over_balance_is_422()
    {
        var tu = await As(_app, "0900000007");
        var (_, body) = await Submit(tu, Supplier, 900_000_000);
        var id = body.GetProperty("transactionId").GetString()!;
        await tu.PostAsync($"/v1/transactions/{id}/proceed", null);
        await AssertError(await Confirm(tu, id), HttpStatusCode.UnprocessableEntity, "INSUFFICIENT_BALANCE");
    }

    [Fact]
    public async Task Safe_mode_new_recipient_above_guardian_threshold_waits_for_guardian_and_can_be_cancelled()
    {
        var lan = await As(_app, "0900000001");
        var (_, body) = await Submit(lan, ScamPolice, 50_000_000, "nop tien tam giu");
        Assert.Equal("GUARDIAN_REQUIRED", body.GetProperty("decision").GetString());
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString());
        Assert.Equal("VERIFY", body.GetProperty("nextAction").GetString());
        var id = body.GetProperty("transactionId").GetString()!;

        var detail = await Json(await lan.GetAsync($"/v1/transactions/{id}"));
        Assert.Equal("TRAN VAN BINH", detail.GetProperty("recipient").GetProperty("displayName").GetString());

        Assert.Equal(HttpStatusCode.OK, (await lan.PostAsync($"/v1/transactions/{id}/cancel", null)).StatusCode);
        await AssertError(await lan.PostAsync($"/v1/transactions/{id}/cancel", null), HttpStatusCode.Conflict, "INVALID_STATE");
    }

    [Fact]
    public async Task Safe_mode_new_recipient_between_thresholds_needs_ai_verification()
    {
        var lan = await As(_app, "0900000001");
        var (_, body) = await Submit(lan, ScamJob, 3_000_000);
        Assert.Equal("AI_VERIFY", body.GetProperty("decision").GetString());
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString());
        Assert.Equal("VERIFY", body.GetProperty("nextAction").GetString());
    }

    [Fact]
    public async Task Familiar_recipient_is_allowed_under_personal_limit_and_warned_above()
    {
        await As(_app, "0900000001");
        await _app.WithDbAsync(async db =>
        {
            var lan = await db.Users.FirstAsync(u => u.PersonaCode == "LAN");
            var khang = await db.Users.FirstAsync(u => u.PersonaCode == "KHANG");
            for (var i = 1; i <= 5; i++) // 5 transfers of 3M spread over 60 days: FAMILIAR, personal limit 6M
                db.Transactions.Add(new Transaction
                {
                    Type = "TRANSFER", SenderUserId = lan.Id, RecipientType = "WALLET", RecipientUserId = khang.Id, RecipientKey = Khang,
                    Amount = 3_000_000, Status = "COMPLETED", CompletedAt = DateTimeOffset.UtcNow.AddDays(-12 * i), CompletedVia = "PIN", IsSeed = true,
                });
            await db.SaveChangesAsync();
        });
        var lanClient = await As(_app, "0900000001");
        var session = (await Json(await lanClient.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();

        async Task<string> Preview(long amount) => (await Json(await lanClient.PostAsJsonAsync(
            $"/v1/transfer-sessions/{session}/preview", new { recipientKey = Khang, amount }))).GetProperty("decision").GetString()!;

        Assert.Equal("ALLOW", await Preview(3_000_000));
        Assert.Equal("WARN", await Preview(30_000_000));
    }

    [Fact]
    public async Task Second_guardian_transaction_in_another_session_is_409()
    {
        var bao = await As(_app, "0900000004");
        await SubmitToGuardians(bao, ScamJob, 10_000_000);
        var session = (await Json(await bao.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();
        await AssertError(await bao.PostAsJsonAsync($"/v1/transfer-sessions/{session}/submit", new { recipientKey = ScamPolice, amount = 10_000_000 }),
            HttpStatusCode.Conflict, "GUARDIAN_PENDING_EXISTS");
    }

    [Fact]
    public async Task Transaction_of_another_user_is_404_and_self_transfer_is_400()
    {
        var tu = await As(_app, "0900000007");
        var (_, body) = await Submit(tu, Khang, 50_000);
        var khang = await As(_app, "0900000002");
        await AssertError(await khang.GetAsync($"/v1/transactions/{body.GetProperty("transactionId").GetString()}"), HttpStatusCode.NotFound, "NOT_FOUND");

        var session = (await Json(await tu.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();
        await AssertError(await tu.PostAsJsonAsync($"/v1/transfer-sessions/{session}/preview", new { recipientKey = "W:0900000007", amount = 1000 }),
            HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }
}

public class FailingEngineApp : TestApp
{
    class DownEngine : IRiskEngineClient
    {
        public Task<ScoreResponse> ScoreAsync(ScoreRequest request, CancellationToken ct = default) => throw new TimeoutException();
        public Task<ThresholdsResponse> SuggestThresholdsAsync(ThresholdsRequest request, CancellationToken ct = default) => throw new TimeoutException();
        public Task<ChatAnalyzeResponse> AnalyzeChatAsync(ChatAnalyzeRequest request, CancellationToken ct = default) => throw new TimeoutException();
        public Task<VerifyPromptsResponse> VerifyPromptsAsync(VerifyPromptsRequest request, CancellationToken ct = default) => throw new TimeoutException();
        public Task<VerifyAnalyzeResponse> VerifyAnalyzeAsync(VerifyAnalyzeRequest request, CancellationToken ct = default) => throw new TimeoutException();
        public Task<System.Text.Json.JsonElement> EvaluationAsync(CancellationToken ct = default) => throw new TimeoutException();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IRiskEngineClient, DownEngine>()));
    }
}

public class EngineFallbackTests(FailingEngineApp app) : IClassFixture<FailingEngineApp>
{
    [Fact]
    public async Task Engine_down_gives_warn_with_system_reason_in_base_layer()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var (_, body) = await TransferTests.Submit(tu, "W:0900000002", 1_000_000);
        Assert.Equal("WARN", body.GetProperty("decision").GetString());
        Assert.Contains("Hệ thống", body.GetProperty("reasons")[0].GetString());
    }

    [Fact]
    public async Task Engine_down_still_requires_guardian_for_new_recipient_above_guardian_threshold_in_safe_mode()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lan, "B:VCB:999901236789", 50_000_000);
        Assert.Equal("GUARDIAN_REQUIRED", body.GetProperty("decision").GetString());
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString());
    }
}

public class TransferReviewFixTests(TestApp app) : IClassFixture<TestApp>
{
    static Task<HttpResponseMessage> Confirm(HttpClient c, string id, string pin, Guid key)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/v1/transactions/{id}/confirm") { Content = JsonContent.Create(new { pin }) };
        req.Headers.Add("Idempotency-Key", key.ToString());
        return c.SendAsync(req);
    }

    [Fact]
    public async Task Confirm_replay_returns_the_balance_of_the_first_answer_even_after_later_transfers()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var (_, first) = await TransferTests.Submit(tu, "W:0900000002", 100_000);
        var id = first.GetProperty("transactionId").GetString()!;
        var key = Guid.NewGuid();
        var answer = (await TransferTests.Json(await Confirm(tu, id, "111111", key))).GetProperty("balance").GetInt64();

        var (_, second) = await TransferTests.Submit(tu, "W:0900000002", 50_000);
        await Confirm(tu, second.GetProperty("transactionId").GetString()!, "111111", Guid.NewGuid());

        var replay = (await TransferTests.Json(await Confirm(tu, id, "111111", key))).GetProperty("balance").GetInt64();
        Assert.Equal(answer, replay);
    }

    [Fact]
    public async Task Confirm_on_a_cancelled_transaction_is_invalid_state_even_with_a_wrong_pin()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var (_, body) = await TransferTests.Submit(tu, "W:0900000002", 100_000);
        var id = body.GetProperty("transactionId").GetString()!;
        await tu.PostAsync($"/v1/transactions/{id}/cancel", null);
        var r = await Confirm(tu, id, "000000", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        Assert.Equal("INVALID_STATE", (await TransferTests.Json(r)).GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Cancel_and_resubmit_withdraw_the_pending_guardian_request()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var (session, id, body) = await TransferTests.SubmitToGuardians(lan, "B:VCB:999901236789", 50_000_000);
        Assert.Equal("GUARDIAN_PENDING", body.GetProperty("status").GetString());
        await app.WithDbAsync(async db => Assert.Equal("PENDING", (await db.GuardianRequests.SingleAsync(r => r.TransactionId == id)).Status));

        // Editing and pressing Transfer again in the same session replaces the attempt.
        var again = await lan.PostAsJsonAsync($"/v1/transfer-sessions/{session}/submit", new { recipientKey = "W:0900000002", amount = 100_000 });
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        await app.WithDbAsync(async db => Assert.Equal("WITHDRAWN", (await db.GuardianRequests.SingleAsync(r => r.TransactionId == id)).Status));
    }
}

public class FallbackNewRecipientTests(FailingEngineApp app) : IClassFixture<FailingEngineApp>
{
    [Fact]
    public async Task Engine_down_treats_a_recipient_paid_only_in_the_last_24_hours_as_new()
    {
        var lan = await TransferTests.As(app, "0900000001");
        await app.WithDbAsync(async db =>
        {
            var lanId = await db.Users.Where(u => u.Phone == "0900000001").Select(u => u.Id).FirstAsync();
            var to = (await db.FindByKeyAsync("B:VCB:999901236789"))!;
            var t = Transaction.NewTransfer(Guid.NewGuid(), lanId, to, 100_000, null, "ALLOW");
            t.Status = "COMPLETED"; t.CompletedAt = DateTimeOffset.UtcNow.AddHours(-1);
            db.Transactions.Add(t);
            await db.SaveChangesAsync();
        });
        var (_, body) = await TransferTests.Submit(lan, "B:VCB:999901236789", 50_000_000);
        Assert.Equal("GUARDIAN_REQUIRED", body.GetProperty("decision").GetString());
    }
}
