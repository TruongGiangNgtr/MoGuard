using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Protection;
using MoGuard.Api.Common.Time;
using MoGuard.Api.Features.Protection;

namespace MoGuard.Tests;

// A clock the test moves by hand, the admin key, and the real notification texts.
public class GapsApp : TestApp
{
    public FakeClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["ADMIN_KEY"] = "test-admin" }));
        builder.ConfigureServices(s => s.Replace(ServiceDescriptor.Singleton<IClock>(Clock)));
    }
}

public class GapsTests : IClassFixture<GapsApp>
{
    static int _n;
    readonly GapsApp app;

    // Tokens are issued with the fake clock, so each test starts from real time.
    public GapsTests(GapsApp app)
    {
        this.app = app;
        app.Clock.Reset();
    }

    async Task<ProtectionSetting> Setting(Guid userId)
    {
        ProtectionSetting? s = null;
        await app.WithDbAsync(async db => s = await db.ProtectionSettings.AsNoTracking().SingleAsync(p => p.UserId == userId));
        return s!;
    }

    static Task<HttpResponseMessage> Patch(HttpClient c, object body) => c.PatchAsJsonAsync("/v1/protection", body);

    // A user with the safe mode on (5M / 20M, wait 60) and the given guardians accepted.
    Task<HttpClient> Safe(params string[] guardians) => Flow.Protected(app, guardians);

    static async Task<Guid> Id(HttpClient c) => await Flow.UserId(c);

    // ---- BE08: change requests ----

    [Fact]
    public async Task Raising_a_threshold_waits_for_a_guardian_then_applies_and_the_second_answer_is_too_late()
    {
        var user = await Safe("0900000002", "0900000003");
        var change = (await TransferTests.Json(await Patch(user, new { thresholdUnusual = 6_000_000 }))).GetProperty("changeRequest");
        var id = change.GetProperty("requestId").GetGuid();
        Assert.Equal("RAISE_THRESHOLD", change.GetProperty("changeType").GetString());
        var pending = (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("pendingChangeRequest");
        Assert.Equal(id, pending.GetProperty("requestId").GetGuid());
        Assert.Equal(5_000_000, (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("thresholdUnusual").GetInt64());

        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var seen = await TransferTests.Json(await khang.GetAsync($"/v1/protection/change-requests/{id}"));
        Assert.True(seen.GetProperty("canDecide").GetBoolean());
        Assert.Equal(6_000_000, seen.GetProperty("payload").GetProperty("thresholdUnusual").GetInt64());
        var n10 = await Flow.Notes(app, await Id(khang), "N10");
        Assert.Contains(n10, n => n.ActionType == "CHANGE_REQUEST" && n.ActionRefId == id);

        Assert.Equal(HttpStatusCode.OK, (await khang.PostAsJsonAsync($"/v1/protection/change-requests/{id}/decision", new { decision = "APPROVE" })).StatusCode);
        Assert.Equal(6_000_000, (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("thresholdUnusual").GetInt64());
        Assert.Equal("REQUEST_ALREADY_DECIDED", await Guardians.ErrorCode(await hoa.PostAsJsonAsync($"/v1/protection/change-requests/{id}/decision", new { decision = "REJECT" })));
        Assert.Equal(2, (await Flow.Notes(app, await Id(hoa), "N16")).Count + (await Flow.Notes(app, await Id(khang), "N16")).Count); // both guardians are told

        var stranger = await Guardians.Fresh(app, $"0944{Interlocked.Increment(ref _n):D6}");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/v1/protection/change-requests/{id}")).StatusCode);
    }

    [Fact]
    public async Task A_rejected_or_withdrawn_request_changes_nothing_and_frees_the_slot()
    {
        var user = await Safe("0900000002");
        var khang = await TransferTests.As(app, "0900000002");
        var first = (await TransferTests.Json(await Patch(user, new { waitMinutes = 30 }))).GetProperty("changeRequest").GetProperty("requestId").GetGuid();
        Assert.Equal("REJECTED", (await TransferTests.Json(await khang.PostAsJsonAsync($"/v1/protection/change-requests/{first}/decision", new { decision = "REJECT" }))).GetProperty("status").GetString());
        Assert.Equal(60, (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("waitMinutes").GetInt32());

        var second = (await TransferTests.Json(await Patch(user, new { waitMinutes = 30 }))).GetProperty("changeRequest").GetProperty("requestId").GetGuid();
        Assert.Equal("FORBIDDEN", await Guardians.ErrorCode(await khang.PostAsync($"/v1/protection/change-requests/{second}/withdraw", null))); // only the owner
        Assert.Equal("WITHDRAWN", (await TransferTests.Json(await user.PostAsync($"/v1/protection/change-requests/{second}/withdraw", null))).GetProperty("status").GetString());
        Assert.Equal("REQUEST_EXPIRED", await Guardians.ErrorCode(await khang.PostAsJsonAsync($"/v1/protection/change-requests/{second}/decision", new { decision = "APPROVE" })));
        Assert.Equal(JsonValueKind.Null, (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("pendingChangeRequest").ValueKind);
    }

    [Fact]
    public async Task Nobody_answering_for_48_hours_applies_the_change_and_tells_the_guardians()
    {
        var user = await Safe("0900000002");
        var me = await Id(user);
        var khangId = await Id(await TransferTests.As(app, "0900000002")); // logged in before the clock moves
        var id = (await TransferTests.Json(await Patch(user, new { waitMinutes = 30 }))).GetProperty("changeRequest").GetProperty("requestId").GetGuid();
        app.Clock.Advance(TimeSpan.FromHours(47));
        await app.WithDbAsync(db => ChangeRequests.SweepChangeRequestsAsync(db, app.Clock.UtcNow, null, default));
        Assert.Equal(60, (await Setting(me)).WaitMinutes);

        app.Clock.Advance(TimeSpan.FromHours(2));
        await app.WithDbAsync(db => ChangeRequests.SweepChangeRequestsAsync(db, app.Clock.UtcNow, null, default));
        Assert.Equal(30, (await Setting(me)).WaitMinutes);
        await app.WithDbAsync(async db => Assert.Equal("TIMEOUT", (await db.ProtectionChangeRequests.SingleAsync(r => r.Id == id)).AppliedVia));
        Assert.Single(await Flow.Notes(app, khangId, "N16"), n => n.Payload.Contains("TIMEOUT"));
        app.Clock.Reset();
    }

    [Fact]
    public async Task Disable_and_removing_the_last_guardian_are_answered_by_that_guardian_while_a_removed_one_cannot_answer_for_himself()
    {
        var user = await Safe("0900000002", "0900000003");
        var links = (await TransferTests.Json(await user.GetAsync("/v1/guardians"))).GetProperty("myGuardians").EnumerateArray().ToList();
        var khangLink = links.Single(l => l.GetProperty("phone").GetString() == "0900000002").GetProperty("linkId").GetGuid();
        var hoaLink = links.Single(l => l.GetProperty("phone").GetString() == "0900000003").GetProperty("linkId").GetGuid();
        var khang = await TransferTests.As(app, "0900000002");
        var hoa = await TransferTests.As(app, "0900000003");

        // Two guardians: Khang is removed by Hoa's answer, never by his own (BR-20).
        var rm = (await TransferTests.Json(await user.PostAsync($"/v1/guardians/links/{khangLink}/removal-request", null))).GetProperty("changeRequest");
        var rmId = rm.GetProperty("requestId").GetGuid();
        Assert.Equal("REMOVE_GUARDIAN", rm.GetProperty("changeType").GetString());
        Assert.Equal("FORBIDDEN", await Guardians.ErrorCode(await khang.PostAsJsonAsync($"/v1/protection/change-requests/{rmId}/decision", new { decision = "APPROVE" })));
        Assert.Equal(HttpStatusCode.OK, (await hoa.PostAsJsonAsync($"/v1/protection/change-requests/{rmId}/decision", new { decision = "APPROVE" })).StatusCode);
        Assert.Equal(1, (await TransferTests.Json(await user.GetAsync("/v1/protection"))).GetProperty("activeGuardianCount").GetInt32());

        // The last guardian: the removal becomes a request to turn the safe mode off, and Hoa answers it.
        var last = (await TransferTests.Json(await user.PostAsync($"/v1/guardians/links/{hoaLink}/removal-request", null))).GetProperty("changeRequest");
        Assert.Equal("DISABLE_SAFE_MODE", last.GetProperty("changeType").GetString());
        var lastId = last.GetProperty("requestId").GetGuid();
        Assert.Equal("CHANGE_REQUEST_PENDING_EXISTS", await Guardians.ErrorCode(await user.PostAsync("/v1/protection/disable", null)));
        Assert.Equal(HttpStatusCode.OK, (await hoa.PostAsJsonAsync($"/v1/protection/change-requests/{lastId}/decision", new { decision = "APPROVE" })).StatusCode);
        var p = await TransferTests.Json(await user.GetAsync("/v1/protection"));
        Assert.Equal(("OFF", 0), (p.GetProperty("safeMode").GetString(), p.GetProperty("activeGuardianCount").GetInt32()));
        Assert.Equal("INVALID_STATE", await Guardians.ErrorCode(await user.PostAsync("/v1/protection/disable", null)));
    }

    [Fact]
    public async Task Disable_asks_every_guardian_and_the_first_answer_turns_the_safe_mode_off_with_the_settings_kept()
    {
        var user = await Safe("0900000002", "0900000003");
        var id = (await TransferTests.Json(await user.PostAsync("/v1/protection/disable", null))).GetProperty("changeRequest").GetProperty("requestId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await (await TransferTests.As(app, "0900000003")).PostAsJsonAsync($"/v1/protection/change-requests/{id}/decision", new { decision = "APPROVE" })).StatusCode);
        var p = await TransferTests.Json(await user.GetAsync("/v1/protection"));
        Assert.Equal(("OFF", 5_000_000L, true), (p.GetProperty("safeMode").GetString(), p.GetProperty("thresholdUnusual").GetInt64(), p.GetProperty("initialSetupDone").GetBoolean()));
    }

    // ---- BE09: mark scam, BE05: fields read back ----

    [Fact]
    public async Task Mark_scam_by_the_sender_or_a_guardian_who_was_asked_keeps_the_balance_and_drops_the_memory()
    {
        var user = await Safe("0900000002", "0900000003");
        var (_, tx, request, _) = await Flow.Wait(user, 50_000_000);
        var khang = await TransferTests.As(app, "0900000002");
        await Flow.Decide(khang, request, "APPROVE");
        Assert.Equal(HttpStatusCode.OK, (await Flow.Confirm(user, tx, "123456")).StatusCode);
        var balance = await Flow.Balance(user);
        await app.WithDbAsync(async db =>
        {
            db.ContextMemories.Add(new ContextMemory { UserId = await db.Users.Where(u => u.Phone == "0900000001").Select(u => u.Id).FirstAsync(), RecipientKey = Flow.ScamPolice, SourceTransactionId = tx, Purpose = "OTHER", Relation = "UNKNOWN" });
            await db.SaveChangesAsync();
        });

        var seen = await TransferTests.Json(await khang.GetAsync($"/v1/guardian-requests/{request}"));
        Assert.Equal((tx, "COMPLETED", false), (seen.GetProperty("transactionId").GetGuid(), seen.GetProperty("transactionStatus").GetString(), seen.GetProperty("isScam").GetBoolean()));
        var n14 = (await Flow.Notes(app, await Id(khang), "N14")).Single();
        Assert.Equal(("GUARDIAN_REQUEST", request), (n14.ActionType, n14.ActionRefId)); // the notification opens the request

        var stranger = await Guardians.Fresh(app, $"0945{Interlocked.Increment(ref _n):D6}");
        Assert.Equal("FORBIDDEN", await Guardians.ErrorCode(await stranger.PostAsync($"/v1/transactions/{tx}/mark-scam", null)));
        var hoa = await TransferTests.As(app, "0900000003"); // was asked too (every guardian gets the request)
        Assert.Equal(HttpStatusCode.OK, (await hoa.PostAsync($"/v1/transactions/{tx}/mark-scam", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.PostAsync($"/v1/transactions/{tx}/mark-scam", null)).StatusCode); // repeating changes nothing

        var detail = await Flow.TxState(user, tx);
        Assert.True(detail.GetProperty("isScam").GetBoolean());
        Assert.Equal(JsonValueKind.String, detail.GetProperty("completedAt").ValueKind);
        Assert.Equal(balance, await Flow.Balance(user));
        await app.WithDbAsync(async db =>
        {
            Assert.Empty(await db.ContextMemories.Where(m => m.SourceTransactionId == tx).ToListAsync());
            Assert.Equal(await db.Users.Where(u => u.Phone == "0900000003").Select(u => u.Id).FirstAsync(), (await db.Transactions.SingleAsync(t => t.Id == tx)).MarkedScamBy); // first mark wins
            Assert.Contains(await db.ScoreHistoryAsync((await db.Transactions.SingleAsync(t => t.Id == tx)).SenderUserId!.Value, app.Clock.UtcNow, default), h => h.MarkedScam);
        });
    }

    [Fact]
    public async Task Mark_scam_needs_a_completed_transfer()
    {
        var user = await Safe("0900000002");
        var (_, _, _) = (0, 0, 0);
        var (_, tx, _, _) = await Flow.Wait(user, 50_000_000);
        Assert.Equal("INVALID_STATE", await Guardians.ErrorCode(await user.PostAsync($"/v1/transactions/{tx}/mark-scam", null)));
        Assert.Equal(HttpStatusCode.NotFound, (await user.PostAsync($"/v1/transactions/{Guid.NewGuid()}/mark-scam", null)).StatusCode);
    }

    // ---- BE13: stable cursor ----

    [Fact]
    public async Task History_paging_loses_and_repeats_nothing_when_many_rows_share_a_timestamp()
    {
        var user = await Guardians.Fresh(app, $"0946{Interlocked.Increment(ref _n):D6}");
        var me = await Id(user);
        var at = app.Clock.UtcNow.AddHours(-1);
        await app.WithDbAsync(async db =>
        {
            for (var i = 0; i < 7; i++) db.Transactions.Add(UserRules.Credit(me, "0946000000", "INCOME", 1_000 + i, at, isSeed: false));
            await db.SaveChangesAsync();
        });
        var seen = new List<Guid>();
        string url = "/v1/me/transactions?limit=2";
        for (var page = 0; page < 20; page++)
        {
            var body = await TransferTests.Json(await user.GetAsync(url));
            seen.AddRange(body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()));
            if (body.GetProperty("nextBefore").ValueKind == JsonValueKind.Null) break;
            url = $"/v1/me/transactions?limit=2&before={Uri.EscapeDataString(body.GetProperty("nextBefore").GetString()!)}&beforeId={body.GetProperty("nextBeforeId").GetGuid()}";
        }
        Assert.Equal(8, seen.Count); // the 100M grant and the 7 rows
        Assert.Equal(seen.Count, seen.Distinct().Count());
    }

    // ---- BE10: console and reset ----

    [Fact]
    public async Task Console_evaluation_is_public_and_null_before_a_measurement()
    {
        var res = await app.CreateClient().GetAsync("/v1/console/evaluation");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await TransferTests.Json(res);
        Assert.Equal(0, body.GetProperty("testCases").GetInt32());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("recall").ValueKind);
    }

    [Fact]
    public async Task Demo_reset_needs_the_admin_key_and_puts_the_personas_back_to_the_seed()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var seedBalance = await Flow.Balance(lan);
        var (_, tx, _, _) = await Flow.Wait(lan, 50_000_000, Flow.ScamPolice);
        await lan.PostAsync($"/v1/transactions/{tx}/cancel", null);
        var (_, ok) = await TransferTests.Submit(lan, "W:0900000002", 100_000);
        await Flow.Confirm(lan, ok.GetProperty("transactionId").GetGuid(), "111111");
        Assert.Equal(seedBalance - 100_000, await Flow.Balance(lan));
        await lan.PatchAsJsonAsync("/v1/protection", new { waitMinutes = 120 });
        var judge = await Guardians.Fresh(app, $"0947{Interlocked.Increment(ref _n):D6}");
        var judgeBalance = await Flow.Balance(judge);

        var anon = app.CreateClient();
        await TransferTests.AssertError(await anon.PostAsync("/v1/admin/demo-reset", null), HttpStatusCode.Forbidden, "ADMIN_KEY_INVALID");
        anon.DefaultRequestHeaders.Add("X-Admin-Key", "test-admin");
        var res = await anon.PostAsync("/v1/admin/demo-reset", null);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await TransferTests.Json(res);
        Assert.True(body.GetProperty("deleted").GetProperty("transactions").GetInt32() >= 2);

        Assert.Equal(seedBalance, await Flow.Balance(lan));
        Assert.Equal(60, (await TransferTests.Json(await lan.GetAsync("/v1/protection"))).GetProperty("waitMinutes").GetInt32());
        Assert.Equal(judgeBalance, await Flow.Balance(judge)); // judge accounts stay
        await app.WithDbAsync(async db =>
        {
            Assert.Equal(7, await db.Users.CountAsync(u => u.PersonaCode != null));
            Assert.Equal(5, await db.GuardianLinks.CountAsync(l => l.Status == "ACTIVE" && l.IsSeed));
            Assert.Equal(5, await db.ContextMemories.CountAsync(m => m.IsSeed));
            Assert.Equal(7, await db.ThresholdHistory.CountAsync(h => h.IsSeed));
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "DEMO_RESET"));
        });
    }

    // ---- BE11: monthly thresholds ----

    [Fact]
    public async Task Monthly_recalculation_caps_a_rise_at_20_percent_tells_the_user_and_does_not_run_twice()
    {
        var user = await Safe("0900000002");
        var me = await Id(user);
        await app.WithDbAsync(async db =>
        {
            // History: many transfers of 4M make the engine suggest much higher thresholds than 5M / 20M... capped to +20%.
            var s = await db.ProtectionSettings.SingleAsync(p => p.UserId == me);
            s.ThresholdsRecalculatedAt = app.Clock.UtcNow;
            for (var i = 0; i < 30; i++)
                db.Transactions.Add(new Transaction
                {
                    Type = "TRANSFER", SenderUserId = me, RecipientType = "WALLET", RecipientUserId = await db.Users.Where(u => u.Phone == "0900000002").Select(u => u.Id).FirstAsync(),
                    RecipientKey = "W:0900000002", Amount = 30_000_000 + i * 1_000_000, Status = "COMPLETED", CompletedAt = app.Clock.UtcNow.AddDays(-10 - i), CompletedVia = "PIN",
                });
            await db.SaveChangesAsync();
        });
        app.Clock.Advance(TimeSpan.FromDays(32));
        await RecalcAsync();
        var p1 = await Setting(me);
        Assert.Equal((6_000_000L, 24_000_000L), (p1.ThresholdUnusual, p1.ThresholdGuardian)); // 5M and 20M, each + 20%
        Assert.Single(await Flow.Notes(app, me, "N12"));

        await RecalcAsync(); // not due again for a month: nothing moves
        Assert.Equal(24_000_000L, (await Setting(me)).ThresholdGuardian);
        await app.WithDbAsync(async db => Assert.Equal(1, await db.ThresholdHistory.CountAsync(h => h.UserId == me && h.Source == "MONTHLY_AI")));
        app.Clock.Reset();
    }

    Task RecalcAsync()
    {
        using var scope = app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ProtectionService>().RecalculateDueAsync(default);
    }
}
