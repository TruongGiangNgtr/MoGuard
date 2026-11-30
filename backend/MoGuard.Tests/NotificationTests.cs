using System.Net;
using System.Text.Json;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Tests;

public class NotificationTests : IClassFixture<DemoClockApp>
{
    readonly DemoClockApp app;

    public NotificationTests(DemoClockApp app)
    {
        this.app = app;
        app.Clock.Reset();
    }

    static async Task<JsonElement> List(HttpClient c, string query = "") => await TransferTests.Json(await c.GetAsync("/v1/notifications" + query));

    static JsonElement Item(JsonElement list, string template) =>
        list.GetProperty("items").EnumerateArray().First(i => i.GetProperty("templateCode").GetString() == template);

    [Fact] // TC-NOTI-01, 02, 03 and the notification steps of TC-DEMO-03, FR-GRD-12
    public async Task Guardian_sees_request_text_and_the_action_points_at_the_request_then_the_user_sees_the_result()
    {
        var user = await Flow.Protected(app);
        var khang = await TransferTests.As(app, "0900000002");
        var (_, tx, request, _) = await Flow.Wait(user);

        var list = await List(khang);
        var n6 = Item(list, "N06");
        Assert.EndsWith("cần bạn xác nhận giao dịch", n6.GetProperty("title").GetString());
        var body = n6.GetProperty("body").GetString()!;
        Assert.Contains("Số tiền: 50.000.000đ", body);
        Assert.Contains("TRAN VAN BINH · VCB •••• 6789 (lần đầu chuyển)", body);
        Assert.Contains("Lý do cần xác nhận:\n• ", body);
        Assert.Equal("GUARDIAN_REQUEST", n6.GetProperty("action").GetProperty("type").GetString());
        Assert.Equal(request, n6.GetProperty("action").GetProperty("refId").GetGuid());
        Assert.False(n6.GetProperty("read").GetBoolean());
        Assert.True(list.GetProperty("unreadCount").GetInt32() >= 1);

        var waiting = Item(await List(user), "N05");
        Assert.Contains("Đã gửi đến: ", waiting.GetProperty("body").GetString());
        Assert.Contains("giao dịch 50.000.000đ cần 1 người thân duyệt", waiting.GetProperty("body").GetString());

        // The button calls the same endpoint as the main screen (FR-NOTI-03).
        Assert.Equal(HttpStatusCode.OK, (await Flow.Decide(khang, n6.GetProperty("action").GetProperty("refId").GetGuid(), "REJECT")).StatusCode);
        var n7 = Item(await List(user), "N07");
        Assert.EndsWith("đã từ chối giao dịch này", n7.GetProperty("title").GetString());
        Assert.Equal(tx, n7.GetProperty("action").GetProperty("refId").GetGuid());
    }

    [Fact] // BR-32, FR-NOTI-01: polling with since returns only what is new; read is idempotent and private
    public async Task Since_returns_only_new_items_and_read_marks_one_for_its_owner_only()
    {
        var user = await Guardians.Fresh(app, "0911000101");
        var first = await List(user);
        Assert.Empty(first.GetProperty("items").EnumerateArray());
        var since = first.GetProperty("serverTime").GetString()!;
        var other = await Guardians.Fresh(app, "0911000102"); // created before the clock moves: tokens are not valid "from the future"

        app.Clock.Advance(TimeSpan.FromMinutes(1)); // clear the overlap window
        var uid = await Flow.UserId(user);
        await app.WithDbAsync(async db =>
        {
            db.Notifications.Add(new Notification { RecipientUserId = uid, TemplateCode = "N13", Payload = "{}", CreatedAt = app.Clock.UtcNow });
            await db.SaveChangesAsync();
        });

        var next = await List(user, $"?since={Uri.EscapeDataString(since)}");
        var item = Item(next, "N13");
        Assert.Equal(1, next.GetProperty("unreadCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("action").ValueKind);

        var id = item.GetProperty("notificationId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/v1/notifications/{id}/read", null)).StatusCode);
        for (var i = 0; i < 2; i++)
        {
            var read = await TransferTests.Json(await user.PostAsync($"/v1/notifications/{id}/read", null));
            Assert.Equal(0, read.GetProperty("unreadCount").GetInt32());
        }
        Assert.True(Item(await List(user), "N13").GetProperty("read").GetBoolean());
    }

    [Fact] // FR-NOTI-02, BR-35, TC-NOTI-03: all 17 templates render, no external link, never ask for OTP or password
    public async Task All_17_templates_render_without_links_or_credential_requests()
    {
        var user = await Guardians.Fresh(app, "0911000103");
        var uid = await Flow.UserId(user);
        var now = app.Clock.UtcNow;
        var payloads = new Dictionary<string, object>
        {
            ["N01"] = new { amount = 10_000_000, recipientName = "NGUYEN VAN C", isNew = true, reason = "Số tiền cao gấp 5 lần mức bạn thường chuyển." },
            ["N02"] = new { signals = new[] { "Người nhắn tự xưng là cơ quan công an", "Có yêu cầu giữ bí mật với gia đình" } },
            ["N03"] = new { clean = true },
            ["N04"] = new { },
            ["N05"] = new { guardians = new[] { "Khang", "Hoa" }, waitUntil = now },
            ["N06"] = new { protectedName = "Bà Lan", amount = 50_000_000, waitUntil = now },
            ["N07"] = new { guardianName = "Khang", decision = "APPROVED" },
            ["N08"] = new { selfConfirmDeadline = now },
            ["N09"] = new { protectedName = "Bà Lan", amount = 50_000_000 },
            ["N10"] = new { protectedName = "Bà Lan", changeType = "DISABLE_SAFE_MODE", autoApplyAt = now },
            ["N11"] = new { protectedName = "Bà Lan" },
            ["N12"] = new { from = 15_000_000, to = 17_000_000 },
            ["N13"] = new { },
            ["N14"] = new { protectedName = "Bà Lan", amount = 50_000_000 },
            ["N15"] = new { protectedName = "Bà Lan", amount = 50_000_000 },
            ["N16"] = new { protectedName = "Bà Lan", changeType = "DISABLE_SAFE_MODE", reason = "TIMEOUT" },
            ["N17"] = new { guardianName = "Hoa", remainingGuardians = new[] { "Khang" }, safeModePaused = false },
        };
        await app.WithDbAsync(async db =>
        {
            foreach (var (code, payload) in payloads)
                db.Notifications.Add(new Notification { RecipientUserId = uid, TemplateCode = code, Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web) });
            await db.SaveChangesAsync();
        });

        var items = (await List(user)).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(17, items.Count);
        foreach (var i in items)
        {
            var text = i.GetProperty("title").GetString() + "\n" + i.GetProperty("body").GetString();
            Assert.False(string.IsNullOrWhiteSpace(i.GetProperty("title").GetString()), i.GetProperty("templateCode").GetString());
            Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("www.", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("OTP", text);
            Assert.DoesNotContain("mật khẩu", text, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains("từ 15.000.000đ lên 17.000.000đ", Item(await List(user), "N12").GetProperty("body").GetString());
        Assert.Contains("Bạn vẫn còn 1 người thân: Khang.", Item(await List(user), "N17").GetProperty("body").GetString());
    }
}
