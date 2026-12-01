using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Tests;

public class ProtectionTests(TestApp app) : IClassFixture<TestApp>
{
    static Task<HttpResponseMessage> Enable(HttpClient c, long unusual, long guardian, int wait = 60, long? usual = null) =>
        c.PostAsJsonAsync("/v1/protection/enable", new { thresholdUnusual = unusual, thresholdGuardian = guardian, waitMinutes = wait, usualAmountAnswer = usual, acknowledged = true });

    static Task<HttpResponseMessage> Patch(HttpClient c, object body) =>
        c.SendAsync(new HttpRequestMessage(HttpMethod.Patch, "/v1/protection") { Content = JsonContent.Create(body) });

    static async Task<JsonElement> Get(HttpClient c) => await TransferTests.Json(await c.GetAsync("/v1/protection"));

    [Fact] // TC-GRD-04
    public async Task Enable_without_an_accepted_guardian_is_refused()
    {
        var user = await Guardians.Fresh(app, "0912000001");
        await Guardians.Invite(user, "0900000002"); // invited, not accepted yet
        var r = await Enable(user, 5_000_000, 20_000_000);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal("SAFE_MODE_REQUIRES_GUARDIAN", await Guardians.ErrorCode(r));
        Assert.Equal("OFF", (await Get(user)).GetProperty("safeMode").GetString());
    }

    [Fact] // TC-SAFE-01, TC-SAFE-02
    public async Task Suggestion_uses_age_defaults_and_the_usual_amount_answer()
    {
        var user = await Guardians.Fresh(app, "0912000002");
        var plain = await TransferTests.Json(await user.GetAsync("/v1/protection/suggestion"));
        Assert.Equal(5_000_000, plain.GetProperty("thresholdUnusual").GetInt64()); // age 36, empty history
        Assert.Equal(20_000_000, plain.GetProperty("thresholdGuardian").GetInt64());
        Assert.Equal("DEFAULT", plain.GetProperty("source").GetString());
        Assert.Equal(0, plain.GetProperty("basedOnTransactions").GetInt32());

        var answered = await TransferTests.Json(await user.GetAsync("/v1/protection/suggestion?usualAmount=2000000"));
        Assert.Equal(4_000_000, answered.GetProperty("thresholdUnusual").GetInt64());
        Assert.Equal(12_000_000, answered.GetProperty("thresholdGuardian").GetInt64());
    }

    [Fact] // TC-SAFE-01, TC-SAFE-02, FR-SAFE-04
    public async Task Enable_sets_thresholds_wait_history_and_audit_and_cannot_repeat()
    {
        var user = await Guardians.WithGuardian(app, "0912000003");
        Assert.Equal(HttpStatusCode.BadRequest, (await Enable(user, 5_000_000, 20_000_000, wait: 45)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enable(user, 20_000_000, 5_000_000)).StatusCode);
        Assert.Equal("OFF", (await Get(user)).GetProperty("safeMode").GetString());

        var r = await Enable(user, 4_000_000, 12_000_000, wait: 120, usual: 2_000_000); // the suggestion for an answer of 2M
        var p = await TransferTests.Json(r);
        Assert.Equal("ON", p.GetProperty("safeMode").GetString());
        Assert.Equal(120, p.GetProperty("waitMinutes").GetInt32());
        Assert.Equal("DEFAULT", p.GetProperty("thresholdSource").GetString());
        Assert.True(p.GetProperty("initialSetupDone").GetBoolean());
        Assert.Equal(1, p.GetProperty("activeGuardianCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await Enable(user, 4_000_000, 12_000_000)).StatusCode);

        var id = (await TransferTests.Json(await user.GetAsync("/v1/me"))).GetProperty("id").GetGuid();
        await app.WithDbAsync(async db =>
        {
            var h = await db.ThresholdHistory.SingleAsync(x => x.UserId == id);
            Assert.Equal(("DEFAULT", 4_000_000L, 12_000_000L), (h.Source, h.ThresholdUnusual, h.ThresholdGuardian));
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "SAFE_MODE_ENABLED" && a.EntityId == id));
        });
    }

    [Fact] // BR-25: thresholds typed by the user at first setup are free and marked USER
    public async Task Thresholds_edited_by_the_user_at_setup_are_stored_as_user()
    {
        var user = await Guardians.WithGuardian(app, "0912000004");
        var p = await TransferTests.Json(await Enable(user, 1_000_000, 3_000_000));
        Assert.Equal("USER", p.GetProperty("thresholdSource").GetString());
        var id = (await TransferTests.Json(await user.GetAsync("/v1/me"))).GetProperty("id").GetGuid();
        await app.WithDbAsync(async db => Assert.Equal("SETUP_USER", (await db.ThresholdHistory.SingleAsync(x => x.UserId == id)).Source));
    }

    [Fact] // TC-SAFE-03, BR-22
    public async Task Raising_protection_applies_at_once_and_lowering_it_becomes_one_request()
    {
        var user = await Guardians.WithGuardian(app, "0912000005");
        Assert.Equal(HttpStatusCode.Conflict, (await Patch(user, new { waitMinutes = 120 })).StatusCode); // not set up yet
        await Enable(user, 5_000_000, 20_000_000, wait: 60);

        var lower = await TransferTests.Json(await Patch(user, new { thresholdUnusual = 3_000_000 }));
        Assert.Equal(3_000_000, lower.GetProperty("applied").GetProperty("thresholdUnusual").GetInt64());
        var longer = await TransferTests.Json(await Patch(user, new { waitMinutes = 120 }));
        Assert.Equal(120, longer.GetProperty("applied").GetProperty("waitMinutes").GetInt32());
        var p = await Get(user);
        Assert.Equal((3_000_000, 20_000_000, 120, "USER"), (p.GetProperty("thresholdUnusual").GetInt32(), p.GetProperty("thresholdGuardian").GetInt32(),
            p.GetProperty("waitMinutes").GetInt32(), p.GetProperty("thresholdSource").GetString()));

        // Raising a threshold lowers protection: it becomes a request (BR-19) while the tightening in the same call applies at once (BR-22).
        var mixed = await TransferTests.Json(await Patch(user, new { thresholdGuardian = 10_000_000, thresholdUnusual = 6_000_000 }));
        Assert.Equal(10_000_000, mixed.GetProperty("applied").GetProperty("thresholdGuardian").GetInt64());
        Assert.Equal(("RAISE_THRESHOLD", "PENDING"), (mixed.GetProperty("changeRequest").GetProperty("changeType").GetString(), mixed.GetProperty("changeRequest").GetProperty("status").GetString()));
        Assert.Equal("CHANGE_REQUEST_PENDING_EXISTS", await Guardians.ErrorCode(await Patch(user, new { waitMinutes = 30 }))); // BR-19
        Assert.Equal(HttpStatusCode.BadRequest, (await Patch(user, new { })).StatusCode);
        Assert.Equal(3_000_000, (await Get(user)).GetProperty("thresholdUnusual").GetInt64()); // the old value stays while the request waits

        var id = (await TransferTests.Json(await user.GetAsync("/v1/me"))).GetProperty("id").GetGuid();
        await app.WithDbAsync(async db =>
        {
            Assert.Equal(2, await db.ThresholdHistory.CountAsync(x => x.UserId == id && x.Source == "USER_DECREASE"));
            Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "PROTECTION_TIGHTENED" && a.EntityId == id));
        });
    }

    [Fact] // BR-21: after PAUSED, enabling again resumes with the settings kept
    public async Task Enable_after_pause_resumes_with_the_old_settings()
    {
        var user = await Guardians.WithGuardian(app, "0912000006");
        await Enable(user, 1_000_000, 3_000_000, wait: 30);
        var myGuardians = (await TransferTests.Json(await user.GetAsync("/v1/guardians"))).GetProperty("myGuardians");
        var khang = await TransferTests.As(app, "0900000002");
        var linkId = (await TransferTests.Json(await khang.GetAsync("/v1/guardians"))).GetProperty("protecting").EnumerateArray()
            .Single(x => x.GetProperty("name").GetString() == "Người Dùng Mới" && x.GetProperty("linkId").GetGuid() == myGuardians[0].GetProperty("linkId").GetGuid()).GetProperty("linkId").GetGuid();
        await khang.PostAsync($"/v1/guardians/links/{linkId}/leave", null);
        Assert.Equal("PAUSED", (await Get(user)).GetProperty("safeMode").GetString());
        Assert.Equal("SAFE_MODE_REQUIRES_GUARDIAN", await Guardians.ErrorCode(await Enable(user, 9, 99)));

        await Guardians.Act(user, await Guardians.Invite(user, "0900000003"), "revoke"); // an invitation alone is not enough
        var hoa = await TransferTests.As(app, "0900000003");
        var invite = await Guardians.Invite(user, "0900000003");
        await Guardians.Act(hoa, invite, "accept");
        var back = await TransferTests.Json(await Enable(user, 9, 99));
        Assert.Equal(("ON", 1_000_000, 30), (back.GetProperty("safeMode").GetString(), back.GetProperty("thresholdUnusual").GetInt32(), back.GetProperty("waitMinutes").GetInt32()));
    }
}

public class ThresholdSuggestionTests
{
    [Fact] // Spec 4.1, 4.2: w = n / (n + 20), P90 and 3 x P95 blended with the age default, rounded up to 100k
    public async Task Mock_blends_the_personal_level_with_the_default_and_ignores_scam_marked_transfers()
    {
        var history = Enumerable.Range(0, 20).Select(i => new ScoreHistoryItem("W:0900000002", 1_000_000, DateTimeOffset.UtcNow.AddDays(-i - 1), false))
            .Concat(Enumerable.Range(0, 5).Select(i => new ScoreHistoryItem("B:VCB:1", 90_000_000, DateTimeOffset.UtcNow.AddDays(-i - 1), true))).ToList();
        var r = await new MockRiskEngineClient().SuggestThresholdsAsync(new ThresholdsRequest(new ScoreUser(40, 900), history, null));
        Assert.Equal((3_000_000L, 11_500_000L, "AI", 20, 0.5), (r.ThresholdUnusual, r.ThresholdGuardian, r.Source, r.BasedOnTransactions, r.PersonalWeight));
    }

    [Fact]
    public async Task Mock_without_history_returns_the_default_for_the_age_group()
    {
        var young = await new MockRiskEngineClient().SuggestThresholdsAsync(new ThresholdsRequest(new ScoreUser(20, 10), [], null));
        Assert.Equal((1_000_000L, 5_000_000L, "DEFAULT"), (young.ThresholdUnusual, young.ThresholdGuardian, young.Source));
    }
}

public class ProtectionEngineDownTests(FailingEngineApp app) : IClassFixture<FailingEngineApp>
{
    [Fact] // API Contract 1.2: engine unavailable, keep the current thresholds
    public async Task Suggestion_keeps_the_current_thresholds_when_the_engine_is_down()
    {
        var user = await Guardians.Fresh(app, "0912000007");
        var r = await TransferTests.Json(await user.GetAsync("/v1/protection/suggestion"));
        Assert.Equal((5_000_000L, 20_000_000L, "DEFAULT"), (r.GetProperty("thresholdUnusual").GetInt64(), r.GetProperty("thresholdGuardian").GetInt64(), r.GetProperty("source").GetString()));
    }
}
