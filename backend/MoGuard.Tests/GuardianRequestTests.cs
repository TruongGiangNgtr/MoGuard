using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MoGuard.Api.Common.Guardians;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Tests;

public class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
    public void Advance(TimeSpan by) => UtcNow += by;

    // Tokens are issued with this clock; back to real time at the start of each test so a new login is not "from the future".
    public void Reset() => UtcNow = DateTimeOffset.UtcNow;
}

// DEMO_MODE on (wait 60 seconds, reminder at second 30) and a clock the test moves by hand.
public class DemoClockApp : TestApp
{
    public FakeClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["DEMO_MODE"] = "true" })); // added after the base class's false
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IClock>(Clock)));
    }

    // Applies every step that has come due, the way the timer job does (from stored timestamps only, in a fresh scope).
    public Task SweepAsync() => WithDbAsync(db => GuardianTimers.SweepAsync(db, Clock, null, CancellationToken.None));
}

static class Flow
{
    public const string ScamPolice = "B:VCB:999901236789";
    static int _n = 0;

    // A new user with the given guardians accepted and safe mode on (5M / 20M, wait 60), so 50M to a new account needs guardians.
    public static async Task<HttpClient> Protected(TestApp app, params string[] guardianPhones)
    {
        var phone = $"093{Interlocked.Increment(ref _n):D7}";
        var user = await Guardians.Fresh(app, phone);
        foreach (var gp in (guardianPhones.Length == 0 ? ["0900000002", "0900000003"] : guardianPhones).Distinct())
        {
            var link = await Guardians.Invite(user, gp, "Người thân");
            Assert.Equal(HttpStatusCode.OK, (await Guardians.Act(await TransferTests.As(app, gp), link, "accept")).StatusCode);
        }
        var enabled = await user.PostAsJsonAsync("/v1/protection/enable", new { thresholdUnusual = 5_000_000, thresholdGuardian = 20_000_000, waitMinutes = 60, acknowledged = true });
        enabled.EnsureSuccessStatusCode();
        return user;
    }

    public static async Task<(Guid Session, Guid Tx, Guid Request, JsonElement Body)> Wait(HttpClient user, long amount = 50_000_000, string key = ScamPolice)
    {
        var (session, tx, body) = await TransferTests.SubmitToGuardians(user, key, amount, "nop tien tam giu");
        Assert.Equal("GUARDIAN_PENDING", body.GetProperty("status").GetString());
        return (session, tx, body.GetProperty("guardianRequest").GetProperty("requestId").GetGuid(), body);
    }

    public static Task<HttpResponseMessage> Decide(HttpClient guardian, Guid request, string decision) =>
        guardian.PostAsJsonAsync($"/v1/guardian-requests/{request}/decision", new { decision });

    public static Task<HttpResponseMessage> Confirm(HttpClient c, Guid tx, string pin, string path = "confirm", bool ack = true, string? key = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, $"/v1/transactions/{tx}/{path}")
        {
            Content = JsonContent.Create(new { pin, acknowledged = ack }), Headers = { { "Idempotency-Key", key ?? Guid.NewGuid().ToString() } },
        };
        return c.SendAsync(req);
    }

    public static async Task<JsonElement> TxState(HttpClient user, Guid tx) => await TransferTests.Json(await user.GetAsync($"/v1/transactions/{tx}"));

    public static async Task<long> Balance(HttpClient c) => (await TransferTests.Json(await c.GetAsync("/v1/me"))).GetProperty("balance").GetInt64();

    public static async Task<Guid> UserId(HttpClient c) => (await TransferTests.Json(await c.GetAsync("/v1/me"))).GetProperty("id").GetGuid();

    public static async Task<List<Notification>> Notes(TestApp app, Guid userId, string template)
    {
        var rows = new List<Notification>();
        await app.WithDbAsync(async db => rows = await db.Notifications.Where(n => n.RecipientUserId == userId && n.TemplateCode == template).ToListAsync());
        return rows;
    }
}

public class GuardianRequestFlowTests : IClassFixture<DemoClockApp>
{
    readonly DemoClockApp app;

    public GuardianRequestFlowTests(DemoClockApp app)
    {
        this.app = app;
        app.Clock.Reset(); // xUnit builds this class once per test
    }

    [Fact] // TC-DEMO-03 (backend part), TC-GRD-10, FR-GRD-03, 04, 09
    public async Task Submit_sends_one_request_to_all_guardians_who_see_only_the_request_and_a_rejection_cancels()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var before = await Flow.Balance(user);
        var (_, tx, request, body) = await Flow.Wait(user);

        var gr = body.GetProperty("guardianRequest");
        Assert.Equal(2, gr.GetProperty("targets").GetArrayLength());
        Assert.All(gr.GetProperty("targets").EnumerateArray(), t => Assert.Equal("SENT", t.GetProperty("deliveryStatus").GetString()));
        Assert.Equal("WAIT_GUARDIAN", body.GetProperty("nextAction").GetString());
        var wait = gr.GetProperty("waitUntil").GetDateTimeOffset() - app.Clock.UtcNow;
        Assert.InRange(wait.TotalSeconds, 55, 61); // DEMO_MODE: 60 seconds

        var userId = await Flow.UserId(user);
        foreach (var g in new[] { "0900000002", "0900000003" })
        {
            var gid = await Flow.UserId(await TransferTests.As(app, g));
            Assert.Single(await Flow.Notes(app, gid, "N06"), n => n.Payload.Contains(request.ToString()) && n.ActionType == "GUARDIAN_REQUEST");
        }
        Assert.Single(await Flow.Notes(app, userId, "N05"));

        // FR-GRD-04, BR-34: the guardian sees the request, never the balance or other transactions, and the account is masked.
        var seen = await TransferTests.Json(await khang.GetAsync($"/v1/guardian-requests/{request}"));
        Assert.Equal(50_000_000, seen.GetProperty("amount").GetInt64());
        Assert.Equal("•••• 6789", seen.GetProperty("recipient").GetProperty("maskedAccount").GetString());
        Assert.Equal("TRAN VAN BINH", seen.GetProperty("recipient").GetProperty("displayName").GetString());
        Assert.Equal("NEW", seen.GetProperty("recipient").GetProperty("familiarity").GetString());
        Assert.Equal("Người Dùng Mới", seen.GetProperty("protectedUser").GetProperty("name").GetString());
        Assert.False(seen.TryGetProperty("balance", out _) || seen.GetProperty("protectedUser").TryGetProperty("balance", out _));
        Assert.Contains(seen.GetProperty("reasons").EnumerateArray(), _ => true);
        Assert.True((await Flow.TxState(user, tx)).GetProperty("guardianRequest").GetProperty("targets").EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "Trần Minh Khang").GetProperty("seen").GetBoolean());

        var rejected = await Flow.Decide(khang, request, "REJECT");
        Assert.Equal("REJECTED", (await TransferTests.Json(rejected)).GetProperty("status").GetString());
        Assert.Equal("CANCELLED", (await Flow.TxState(user, tx)).GetProperty("status").GetString());
        Assert.Equal(before, await Flow.Balance(user));
        Assert.Single(await Flow.Notes(app, userId, "N07"));
        var late = await Flow.Decide(hoa, request, "APPROVE");
        Assert.Equal("REQUEST_ALREADY_DECIDED", await Guardians.ErrorCode(late));
        var (_, again) = await TransferTests.Submit(user, "W:0900000002", 10_000); // BR-14: a new transaction is possible
        Assert.Equal("ALLOW", again.GetProperty("decision").GetString());
    }

    [Fact] // TC-GRD-10: only the guardians the request was sent to
    public async Task A_stranger_cannot_view_or_answer_and_an_unknown_request_is_404()
    {
        var user = await Flow.Protected(app);
        var (_, _, request, _) = await Flow.Wait(user);
        var tu = await TransferTests.As(app, "0900000007");
        Assert.Equal(HttpStatusCode.Forbidden, (await tu.GetAsync($"/v1/guardian-requests/{request}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Decide(tu, request, "APPROVE")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tu.GetAsync($"/v1/guardian-requests/{Guid.NewGuid()}")).StatusCode);
        var khang = await TransferTests.As(app, "0900000002");
        Assert.Equal(HttpStatusCode.BadRequest, (await khang.PostAsJsonAsync($"/v1/guardian-requests/{request}/decision", new { decision = "MAYBE" })).StatusCode);
    }

    [Fact] // BR-21: a guardian who has left can no longer see or answer a request that is still waiting for the others
    public async Task A_guardian_who_left_cannot_see_or_answer_but_the_others_still_can()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var (_, tx, request, _) = await Flow.Wait(user);
        var hoaLink = (await TransferTests.Json(await user.GetAsync("/v1/guardians"))).GetProperty("myGuardians").EnumerateArray()
            .Single(g => g.GetProperty("name").GetString() == "Trần Thu Hoa").GetProperty("linkId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await hoa.PostAsync($"/v1/guardians/links/{hoaLink}/leave", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await hoa.GetAsync($"/v1/guardian-requests/{request}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Flow.Decide(hoa, request, "APPROVE")).StatusCode);
        Assert.Equal("GUARDIAN_PENDING", (await Flow.TxState(user, tx)).GetProperty("status").GetString()); // nothing was decided
        Assert.Equal("APPROVED", (await TransferTests.Json(await Flow.Decide(khang, request, "APPROVE"))).GetProperty("status").GetString());
    }

    [Fact] // BR-12, BR-13, FR-GRD-05, 08 (TC-DEMO-09)
    public async Task First_answer_wins_and_an_approval_lets_the_user_confirm_within_15_minutes()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var before = await Flow.Balance(user);
        var (_, tx, request, _) = await Flow.Wait(user);

        Assert.Equal("APPROVED", (await TransferTests.Json(await Flow.Decide(khang, request, "APPROVE"))).GetProperty("status").GetString());
        var lost = await Flow.Decide(hoa, request, "REJECT");
        Assert.Equal(HttpStatusCode.Conflict, lost.StatusCode);
        Assert.Equal("Trần Minh Khang", (await TransferTests.Json(lost)).GetProperty("error").GetProperty("details").GetProperty("decidedByName").GetString());
        var state = await Flow.TxState(user, tx);
        Assert.Equal("APPROVED", state.GetProperty("status").GetString());
        Assert.Equal("Trần Minh Khang", state.GetProperty("guardianRequest").GetProperty("decidedBy").GetString());
        var hoaView = await TransferTests.Json(await hoa.GetAsync($"/v1/guardian-requests/{request}"));
        Assert.Equal("Trần Minh Khang", hoaView.GetProperty("decidedByName").GetString()); // FR-GRD-05

        var done = await TransferTests.Json(await Flow.Confirm(user, tx, "123456"));
        Assert.Equal("COMPLETED", done.GetProperty("status").GetString());
        Assert.Equal(before - 50_000_000, await Flow.Balance(user));
        foreach (var g in new[] { khang, hoa }) // N14 to each guardian when the money goes
            Assert.Single(await Flow.Notes(app, await Flow.UserId(g), "N14"), n => n.Payload.Contains(request.ToString()));
    }

    [Fact] // BR-13: valid 15 minutes
    public async Task An_approval_older_than_15_minutes_cannot_be_used()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var before = await Flow.Balance(user);
        var (_, tx, request, _) = await Flow.Wait(user);
        await Flow.Decide(khang, request, "APPROVE");

        app.Clock.Advance(TimeSpan.FromMinutes(14));
        await app.SweepAsync();
        Assert.Equal("APPROVED", (await Flow.TxState(user, tx)).GetProperty("status").GetString());

        app.Clock.Advance(TimeSpan.FromMinutes(2));
        var late = await Flow.Confirm(user, tx, "123456");
        Assert.Equal("APPROVAL_EXPIRED", await Guardians.ErrorCode(late));
        await app.SweepAsync();
        Assert.Equal("EXPIRED", (await Flow.TxState(user, tx)).GetProperty("status").GetString());
        Assert.Equal("APPROVAL_EXPIRED", await Guardians.ErrorCode(await Flow.Confirm(user, tx, "123456"))); // still the same answer once the timer has run
        Assert.Equal(before, await Flow.Balance(user));
    }

    [Fact] // BR-11, BR-15, FR-GRD-07, 10, 16: reminder, expiry, resend; TC-DEMO-08, TC-GRD-12, 13, 14, TC-OPS-03
    public async Task Silence_gives_one_reminder_then_self_confirm_or_resend_with_a_fixed_deadline()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var (_, tx, round1, _) = await Flow.Wait(user);
        var userId = await Flow.UserId(user);
        var khangId = await Flow.UserId(khang);

        app.Clock.Advance(TimeSpan.FromSeconds(31)); // reminder at second 30
        await app.SweepAsync();
        await app.SweepAsync(); // only once
        Assert.Equal(2, (await Flow.Notes(app, khangId, "N06")).Count(n => n.Payload.Contains(round1.ToString()))); // request + one reminder
        Assert.Contains(await Flow.Notes(app, khangId, "N06"), n => n.Payload.Contains("\"reminder\":true"));

        app.Clock.Advance(TimeSpan.FromSeconds(31)); // the wait is over, a restart in between changes nothing: only stored timestamps count
        await app.SweepAsync();
        var state = await Flow.TxState(user, tx);
        Assert.Equal("SELF_CONFIRM_AVAILABLE", state.GetProperty("status").GetString());
        Assert.Equal("WAIT_EXPIRED", state.GetProperty("guardianRequest").GetProperty("status").GetString());
        var deadline = state.GetProperty("guardianRequest").GetProperty("selfConfirmDeadline").GetDateTimeOffset();
        Assert.Single(await Flow.Notes(app, userId, "N08"));
        Assert.Equal("REQUEST_EXPIRED", await Guardians.ErrorCode(await Flow.Decide(khang, round1, "APPROVE"))); // TC-GRD-13
        Assert.Equal("WAIT_EXPIRED", (await TransferTests.Json(await khang.GetAsync($"/v1/guardian-requests/{round1}"))).GetProperty("status").GetString());

        // TC-GRD-14: resend again and again, never two requests waiting at once.
        for (var i = 2; i <= 4; i++)
        {
            var resent = await TransferTests.Json(await user.PostAsync($"/v1/transactions/{tx}/guardian-request/resend", null));
            Assert.Equal("GUARDIAN_PENDING", resent.GetProperty("status").GetString());
            Assert.Equal(i, resent.GetProperty("guardianRequest").GetProperty("round").GetInt32());
            Assert.Equal(deadline, resent.GetProperty("guardianRequest").GetProperty("selfConfirmDeadline").GetDateTimeOffset()); // BR-15: not reset
            Assert.Equal(HttpStatusCode.Conflict, (await user.PostAsync($"/v1/transactions/{tx}/guardian-request/resend", null)).StatusCode);
            await app.WithDbAsync(async db => Assert.Equal(1, await db.GuardianRequests.CountAsync(r => r.ProtectedUserId == userId && r.Status == "PENDING")));
            if (i < 4) { app.Clock.Advance(TimeSpan.FromSeconds(61)); await app.SweepAsync(); }
        }
        var round4 = (await Flow.TxState(user, tx)).GetProperty("guardianRequest").GetProperty("requestId").GetGuid();
        Assert.Equal("REQUEST_EXPIRED", await Guardians.ErrorCode(await Flow.Decide(khang, round1, "REJECT"))); // an old round stays expired
        Assert.Equal("REJECTED", (await TransferTests.Json(await Flow.Decide(khang, round4, "REJECT"))).GetProperty("status").GetString());
        Assert.Equal("CANCELLED", (await Flow.TxState(user, tx)).GetProperty("status").GetString());
        Assert.Equal("REQUEST_ALREADY_DECIDED", await Guardians.ErrorCode(await Flow.Decide(hoa, round4, "APPROVE")));
    }

    [Fact] // BR-15, FR-GRD-10
    public async Task Self_confirm_needs_the_acknowledgement_and_the_pin_and_tells_the_guardians()
    {
        var user = await Flow.Protected(app);
        var guardianIds = new List<Guid>();
        foreach (var g in new[] { "0900000002", "0900000003" }) guardianIds.Add(await Flow.UserId(await TransferTests.As(app, g))); // log in before the clock moves
        var before = await Flow.Balance(user);
        var (_, tx, request, _) = await Flow.Wait(user);
        Assert.Equal("INVALID_STATE", await Guardians.ErrorCode(await Flow.Confirm(user, tx, "123456", "self-confirm"))); // still waiting
        Assert.NotEqual(Guid.Empty, request);

        app.Clock.Advance(TimeSpan.FromSeconds(61));
        await app.SweepAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Flow.Confirm(user, tx, "123456", "self-confirm", ack: false)).StatusCode);
        Assert.Equal("INVALID_PIN", await Guardians.ErrorCode(await Flow.Confirm(user, tx, "000000", "self-confirm")));
        Assert.Equal(before, await Flow.Balance(user));

        var key = Guid.NewGuid().ToString();
        var done = await TransferTests.Json(await Flow.Confirm(user, tx, "123456", "self-confirm", key: key));
        Assert.Equal("COMPLETED", done.GetProperty("status").GetString());
        Assert.Equal(before - 50_000_000, done.GetProperty("balance").GetInt64());
        var replay = await TransferTests.Json(await Flow.Confirm(user, tx, "123456", "self-confirm", key: key));
        Assert.Equal(done.GetProperty("balance").GetInt64(), replay.GetProperty("balance").GetInt64());
        Assert.Equal(before - 50_000_000, await Flow.Balance(user));
        foreach (var gid in guardianIds)
            Assert.Single(await Flow.Notes(app, gid, "N09"), n => n.Payload.Contains(request.ToString()));
        var id = await Flow.UserId(user);
        await app.WithDbAsync(async db =>
        {
            Assert.Equal("SELF_CONFIRM", (await db.Transactions.SingleAsync(t => t.Id == tx)).CompletedVia);
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "SELF_CONFIRMED" && a.EntityId == tx && a.ActorUserId == id));
        });
        Assert.NotEqual(Guid.Empty, request);
    }

    [Fact] // BR-15: 24 hours since the first wait ended, whether waiting to self-confirm or in a resend
    public async Task The_24_hour_deadline_expires_the_transaction_and_a_waiting_resend()
    {
        var user = await Flow.Protected(app);
        var (_, expired, _, _) = await Flow.Wait(user);
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        await app.SweepAsync();
        app.Clock.Advance(TimeSpan.FromHours(24));
        await app.SweepAsync();
        Assert.Equal("EXPIRED", (await Flow.TxState(user, expired)).GetProperty("status").GetString());
        Assert.Equal("INVALID_STATE", await Guardians.ErrorCode(await Flow.Confirm(user, expired, "123456", "self-confirm")));

        var (_, tx, _, _) = await Flow.Wait(user); // the pending slot is free again
        app.Clock.Advance(TimeSpan.FromSeconds(61));
        await app.SweepAsync();
        Assert.Equal(HttpStatusCode.OK, (await user.PostAsync($"/v1/transactions/{tx}/guardian-request/resend", null)).StatusCode);
        app.Clock.Advance(TimeSpan.FromHours(25)); // past the deadline while the resend is still waiting
        await app.SweepAsync();
        var state = await Flow.TxState(user, tx);
        Assert.Equal("EXPIRED", state.GetProperty("status").GetString());
        Assert.Equal("WAIT_EXPIRED", state.GetProperty("guardianRequest").GetProperty("status").GetString());
    }

    [Fact] // BR-16, FR-GRD-14 (TC-GRD-06)
    public async Task A_second_guardian_transaction_is_blocked_but_allow_and_warn_still_run()
    {
        var user = await Flow.Protected(app);
        var (_, tx, _, _) = await Flow.Wait(user);
        var second = await TransferTests.Json(await user.PostAsJsonAsync($"/v1/transfer-sessions/{(await TransferTests.Json(await user.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid()}/submit",
            new { recipientKey = "B:TCB:999902458812", amount = 60_000_000 }));
        Assert.Equal("GUARDIAN_PENDING_EXISTS", second.GetProperty("error").GetProperty("code").GetString());
        Assert.Equal(tx, second.GetProperty("error").GetProperty("details").GetProperty("transactionId").GetGuid());
        var (_, allow) = await TransferTests.Submit(user, "W:0900000002", 10_000);
        Assert.Equal("ALLOW", allow.GetProperty("decision").GetString());
    }

    [Fact] // FR-GRD-11 (TC-GRD-07): changing the amount in the same session withdraws the old request
    public async Task Changing_the_amount_withdraws_the_old_request_tells_the_guardians_and_assesses_again()
    {
        var user = await Flow.Protected(app);
        var (session, tx, oldRequest, _) = await Flow.Wait(user);
        var again = await user.PostAsJsonAsync($"/v1/transfer-sessions/{session}/submit", new { recipientKey = Flow.ScamPolice, amount = 45_000_000 });
        var body = await TransferTests.Json(again);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal("VERIFYING", body.GetProperty("status").GetString()); // the new amount is assessed again and the story is told again
        var newTx = body.GetProperty("transactionId").GetGuid();
        var (_, story) = await TransferTests.Story(user, newTx);
        Assert.Equal("GUARDIAN_PENDING", story.GetProperty("status").GetString());
        Assert.NotEqual(oldRequest, story.GetProperty("guardianRequest").GetProperty("requestId").GetGuid());

        Assert.Equal("CANCELLED", (await Flow.TxState(user, tx)).GetProperty("status").GetString());
        await app.WithDbAsync(async db =>
        {
            Assert.Equal("WITHDRAWN", (await db.GuardianRequests.SingleAsync(r => r.Id == oldRequest)).Status);
            Assert.Equal(1, await db.GuardianRequests.CountAsync(r => r.TransactionId == newTx && r.Status == "PENDING"));
        });
        foreach (var g in new[] { "0900000002", "0900000003" })
            Assert.Single(await Flow.Notes(app, await Flow.UserId(await TransferTests.As(app, g)), "N15"), n => n.Payload.Contains(oldRequest.ToString()));
        var khang = await TransferTests.As(app, "0900000002");
        Assert.Equal("REQUEST_EXPIRED", await Guardians.ErrorCode(await Flow.Decide(khang, oldRequest, "APPROVE")));
    }

    [Fact] // FR-GRD-12 (TC-TRF-06): cancel while waiting
    public async Task Cancelling_while_waiting_withdraws_the_request_and_tells_the_guardians_without_moving_money()
    {
        var user = await Flow.Protected(app);
        var before = await Flow.Balance(user);
        var (_, tx, request, _) = await Flow.Wait(user);
        var cancelled = await TransferTests.Json(await user.PostAsync($"/v1/transactions/{tx}/cancel", null));
        Assert.Equal("CANCELLED", cancelled.GetProperty("status").GetString());
        Assert.Equal(before, await Flow.Balance(user));
        await app.WithDbAsync(async db => Assert.Equal("WITHDRAWN", (await db.GuardianRequests.SingleAsync(r => r.Id == request)).Status));
        foreach (var g in new[] { "0900000002", "0900000003" })
            Assert.Single(await Flow.Notes(app, await Flow.UserId(await TransferTests.As(app, g)), "N15"), n => n.Payload.Contains(request.ToString()));
    }

    [Fact] // BR-21, BR-15 (TC-GRD-09): the last guardian leaves, the waiting transaction still runs to its end
    public async Task A_guardian_leaving_does_not_stop_a_waiting_request()
    {
        var user = await Flow.Protected(app, "0900000003");
        var hoa = await TransferTests.As(app, "0900000003");
        var (_, tx, request, _) = await Flow.Wait(user);
        var link = (await TransferTests.Json(await user.GetAsync("/v1/guardians"))).GetProperty("myGuardians")[0].GetProperty("linkId").GetGuid();
        var left = await hoa.PostAsync($"/v1/guardians/links/{link}/leave", null);
        Assert.Equal("PAUSED", (await TransferTests.Json(left)).GetProperty("safeMode").GetString());
        Assert.Equal("GUARDIAN_PENDING", (await Flow.TxState(user, tx)).GetProperty("status").GetString());

        app.Clock.Advance(TimeSpan.FromSeconds(61));
        await app.SweepAsync();
        Assert.Equal("SELF_CONFIRM_AVAILABLE", (await Flow.TxState(user, tx)).GetProperty("status").GetString());
        var resend = await user.PostAsync($"/v1/transactions/{tx}/guardian-request/resend", null); // no ACTIVE guardian left
        Assert.Equal(HttpStatusCode.Conflict, resend.StatusCode);
        Assert.Equal("INVALID_STATE", await Guardians.ErrorCode(resend));
        await app.WithDbAsync(async db => Assert.Equal("WAIT_EXPIRED", (await db.GuardianRequests.SingleAsync(r => r.Id == request)).Status));
    }
}

public class GuardianRequestPlainClockTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact] // BR-11: outside DEMO_MODE the wait is the user's setting and the reminder is at the middle of it
    public async Task Wait_follows_the_chosen_wait_minutes_and_the_reminder_is_in_the_middle()
    {
        var user = await Guardians.Fresh(app, "0914000001");
        var link = await Guardians.Invite(user, "0900000002");
        await Guardians.Act(await TransferTests.As(app, "0900000002"), link, "accept");
        (await user.PostAsJsonAsync("/v1/protection/enable", new { thresholdUnusual = 5_000_000, thresholdGuardian = 20_000_000, waitMinutes = 120, acknowledged = true })).EnsureSuccessStatusCode();
        var (_, _, request, _) = await Flow.Wait(user);
        await app.WithDbAsync(async db =>
        {
            var r = await db.GuardianRequests.SingleAsync(x => x.Id == request);
            var created = r.CreatedAt;
            Assert.InRange((r.WaitUntil - created).TotalMinutes, 119, 121);
            Assert.InRange((r.RemindAt - created).TotalMinutes, 59, 61);
            Assert.InRange((r.SelfConfirmDeadline!.Value - r.WaitUntil).TotalHours, 23.99, 24.01);
        });
    }
}
