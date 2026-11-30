using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Tests;

static class Guardians
{
    // A brand-new user (registered through the API, age 36 by default), logged in.
    public static async Task<HttpClient> Fresh(TestApp app, string phone, string dob = "1990-05-05")
    {
        await app.SeedAsync();
        var c = app.CreateClient();
        var r = await c.PostAsJsonAsync("/v1/auth/register", new { phone, fullName = "Người Dùng Mới", dateOfBirth = dob, pin = "123456" });
        r.EnsureSuccessStatusCode();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await TransferTests.Json(r)).GetProperty("token").GetString());
        return c;
    }

    public static async Task<JsonElement> Invite(HttpClient c, string phone, string? label = null, HttpStatusCode expect = HttpStatusCode.Created)
    {
        var r = await c.PostAsJsonAsync("/v1/guardians/invitations", new { phone, relationLabel = label });
        Assert.Equal(expect, r.StatusCode);
        return await TransferTests.Json(r);
    }

    public static async Task<HttpResponseMessage> Act(HttpClient c, JsonElement link, string action) =>
        await c.PostAsync($"/v1/guardians/links/{link.GetProperty("linkId").GetGuid()}/{action}", null);

    public static async Task<string> ErrorCode(HttpResponseMessage r) =>
        (await TransferTests.Json(r)).GetProperty("error").GetProperty("code").GetString()!;

    // A fresh user with one accepted guardian (KHANG).
    public static async Task<HttpClient> WithGuardian(TestApp app, string phone)
    {
        var c = await Fresh(app, phone);
        var link = await Invite(c, "0900000002", "Con trai");
        var khang = await TransferTests.As(app, "0900000002");
        Assert.Equal(HttpStatusCode.OK, (await Act(khang, link, "accept")).StatusCode);
        return c;
    }
}

public class GuardianTests(TestApp app) : IClassFixture<TestApp>
{
    [Fact] // TC-GRD-01
    public async Task Invite_rejects_unknown_phone_and_self_and_notifies_the_invitee()
    {
        var user = await Guardians.Fresh(app, "0911000001");
        Assert.Equal("PHONE_NOT_REGISTERED", await Guardians.ErrorCode(await user.PostAsJsonAsync("/v1/guardians/invitations", new { phone = "0999999999" })));
        var self = await user.PostAsJsonAsync("/v1/guardians/invitations", new { phone = "0911000001" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, self.StatusCode);
        Assert.Equal("CANNOT_INVITE_SELF", await Guardians.ErrorCode(self));

        var link = await Guardians.Invite(user, "0900000002", "Con trai");
        Assert.Equal("INVITED", link.GetProperty("status").GetString());
        var again = await user.PostAsJsonAsync("/v1/guardians/invitations", new { phone = "0900000002" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);

        var khang = await TransferTests.As(app, "0900000002");
        var received = (await TransferTests.Json(await khang.GetAsync("/v1/guardians"))).GetProperty("invitationsReceived").EnumerateArray();
        Assert.Contains(received, i => i.GetProperty("linkId").GetGuid() == link.GetProperty("linkId").GetGuid() && i.GetProperty("relationLabel").GetString() == "Con trai");
        await app.WithDbAsync(async db =>
        {
            var n = await db.Notifications.SingleAsync(x => x.ActionRefId == link.GetProperty("linkId").GetGuid());
            Assert.Equal("N11", n.TemplateCode);
            Assert.Equal("INVITATION", n.ActionType);
        });
    }

    [Fact] // TC-GRD-02
    public async Task Accept_decline_and_revoke_move_the_link_and_only_the_right_person_can()
    {
        var user = await Guardians.Fresh(app, "0911000002");
        var hoa = await TransferTests.As(app, "0900000003");
        var thu = await TransferTests.As(app, "0900000005");
        var khang = await TransferTests.As(app, "0900000002");

        var toHoa = await Guardians.Invite(user, "0900000003");
        Assert.Equal(HttpStatusCode.NotFound, (await Guardians.Act(thu, toHoa, "accept")).StatusCode); // not the invitee
        Assert.Equal(HttpStatusCode.NotFound, (await Guardians.Act(hoa, toHoa, "revoke")).StatusCode); // only the inviter revokes
        Assert.Equal("ACTIVE", (await TransferTests.Json(await Guardians.Act(hoa, toHoa, "accept"))).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Guardians.Act(hoa, toHoa, "accept")).StatusCode);

        var toThu = await Guardians.Invite(user, "0900000005");
        Assert.Equal("DECLINED", (await TransferTests.Json(await Guardians.Act(thu, toThu, "decline"))).GetProperty("status").GetString());

        var toKhang = await Guardians.Invite(user, "0900000002");
        Assert.Equal("REVOKED", (await TransferTests.Json(await Guardians.Act(user, toKhang, "revoke"))).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Guardians.Act(khang, toKhang, "accept")).StatusCode);

        var mine = (await TransferTests.Json(await user.GetAsync("/v1/guardians"))).GetProperty("myGuardians").EnumerateArray().ToList();
        Assert.Single(mine); // declined and revoked links are no longer listed
        Assert.Equal("ACTIVE", mine[0].GetProperty("status").GetString());
    }

    [Fact] // TC-GRD-03
    public async Task A_fourth_guardian_is_refused_until_a_slot_is_free()
    {
        var user = await Guardians.Fresh(app, "0911000003");
        await Guardians.Invite(user, "0900000002");
        await Guardians.Invite(user, "0900000003");
        var toThu = await Guardians.Invite(user, "0900000005");
        var fourth = await user.PostAsJsonAsync("/v1/guardians/invitations", new { phone = "0900000004" });
        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);
        Assert.Equal("GUARDIAN_LIMIT_REACHED", await Guardians.ErrorCode(fourth));

        await Guardians.Act(user, toThu, "revoke");
        await Guardians.Invite(user, "0900000004");
    }

    [Fact] // TC-GRD-08, BR-21
    public async Task Last_guardian_leaving_pauses_safe_mode_tells_the_user_and_drops_to_the_base_layer()
    {
        var an = await TransferTests.As(app, "0900000006");
        var hoa = await TransferTests.As(app, "0900000003");
        var protecting = (await TransferTests.Json(await hoa.GetAsync("/v1/guardians"))).GetProperty("protecting").EnumerateArray();
        var link = protecting.Single(p => p.GetProperty("name").GetString() == "Đỗ Minh An");

        var left = await hoa.PostAsync($"/v1/guardians/links/{link.GetProperty("linkId").GetGuid()}/leave", null);
        var body = await TransferTests.Json(left);
        Assert.Equal("LEFT", body.GetProperty("status").GetString());
        Assert.Equal("PAUSED", body.GetProperty("safeMode").GetString());
        Assert.Equal("PAUSED", (await TransferTests.Json(await an.GetAsync("/v1/protection"))).GetProperty("safeMode").GetString());
        await app.WithDbAsync(async db =>
        {
            var n = await db.Notifications.SingleAsync(x => x.TemplateCode == "N17" && x.Payload.Contains("\"safeModePaused\":true"));
            Assert.Equal("Trần Thu Hoa", JsonDocument.Parse(n.Payload).RootElement.GetProperty("guardianName").GetString());
        });

        // Base layer now: a risky transfer only gets WARN, no guardian (BR-01).
        var (_, tx) = await TransferTests.Submit(an, "B:VCB:999901236789", 50_000_000, "nop tien tam giu");
        Assert.Equal("WARN", tx.GetProperty("decision").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Guardians.Act(hoa, link, "leave")).StatusCode); // already LEFT
    }

    [Fact] // TC-GRD-11, BR-18
    public async Task A_user_can_guard_someone_and_turn_on_their_own_safe_mode_independently()
    {
        var thuPersona = await TransferTests.As(app, "0900000005");
        var link = await Guardians.Invite(thuPersona, "0900000002");
        var khang = await TransferTests.As(app, "0900000002");
        await Guardians.Act(khang, link, "accept");

        var enabled = await thuPersona.PostAsJsonAsync("/v1/protection/enable", new { thresholdUnusual = 5_000_000, thresholdGuardian = 20_000_000, waitMinutes = 60 });
        Assert.Equal("ON", (await TransferTests.Json(enabled)).GetProperty("safeMode").GetString());

        var bao = await TransferTests.As(app, "0900000004");
        Assert.Equal("ON", (await TransferTests.Json(await bao.GetAsync("/v1/protection"))).GetProperty("safeMode").GetString());
        var protecting = (await TransferTests.Json(await thuPersona.GetAsync("/v1/guardians"))).GetProperty("protecting").EnumerateArray();
        Assert.Contains(protecting, p => p.GetProperty("name").GetString() == "Lê Quốc Bảo" && p.GetProperty("status").GetString() == "ACTIVE");
    }
}
