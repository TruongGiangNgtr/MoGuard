using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Tests;

// Test Plan 5.1 / 5.2 cases that need extra checks beyond the flow tests in TransferTests.
public class TransferAcceptanceTests(TestApp app) : IClassFixture<TestApp>
{
    static async Task<long> Balance(HttpClient c) => (await TransferTests.Json(await c.GetAsync("/v1/me"))).GetProperty("balance").GetInt64();

    static async Task<string> Status(HttpClient c, string id) =>
        (await TransferTests.Json(await c.GetAsync($"/v1/transactions/{id}"))).GetProperty("status").GetString()!;

    static Task<HttpResponseMessage> Confirm(HttpClient c, string id, string pin) =>
        c.SendAsync(new HttpRequestMessage(HttpMethod.Post, $"/v1/transactions/{id}/confirm")
        {
            Content = JsonContent.Create(new { pin }), Headers = { { "Idempotency-Key", Guid.NewGuid().ToString() } },
        });

    [Fact] // TC-ACC-06
    public async Task Over_balance_confirm_keeps_balance_and_leaves_the_transaction_open()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var before = await Balance(tu);
        var (_, body) = await TransferTests.Submit(tu, "B:VPB:999906987150", before + 1);
        var id = body.GetProperty("transactionId").GetString()!;
        await tu.PostAsync($"/v1/transactions/{id}/proceed", null);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Confirm(tu, id, "111111")).StatusCode);
        Assert.Equal(before, await Balance(tu));
        Assert.Equal("AWAITING_PIN", await Status(tu, id));
    }

    [Fact] // TC-ACC-07
    public async Task Wrong_pin_keeps_balance_and_the_transaction_open()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var before = await Balance(tu);
        var (_, body) = await TransferTests.Submit(tu, "W:0900000002", 50_000);
        var id = body.GetProperty("transactionId").GetString()!;
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Confirm(tu, id, "000000")).StatusCode);
        Assert.Equal(before, await Balance(tu));
        Assert.Equal("AWAITING_PIN", await Status(tu, id));
    }

    [Fact] // TC-TRF-02
    public async Task Base_layer_user_sending_a_huge_amount_to_a_stranger_only_gets_warn()
    {
        var khang = await TransferTests.As(app, "0900000002");
        var (_, body) = await TransferTests.Submit(khang, "B:VCB:999901236789", 500_000_000, "nop tien tam giu");
        Assert.Equal("WARN", body.GetProperty("decision").GetString());
        Assert.Equal("DRAFT", body.GetProperty("status").GetString());
    }

    [Fact] // TC-TRF-06: cancel at the WARN card and while verifying; money untouched
    public async Task Cancel_at_warn_card_and_while_verifying_does_not_move_money()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var lan = await TransferTests.As(app, "0900000001");
        var tuBefore = await Balance(tu);
        var lanBefore = await Balance(lan);
        var (_, warn) = await TransferTests.Submit(tu, "B:VPB:999906987150", 15_000_000);
        var (_, verifying) = await TransferTests.Submit(lan, "B:TCB:999902458812", 3_000_000);
        Assert.Equal("DRAFT", warn.GetProperty("status").GetString());
        Assert.Equal("VERIFYING", verifying.GetProperty("status").GetString());
        foreach (var (c, b) in new[] { (tu, warn), (lan, verifying) })
        {
            var r = await c.PostAsync($"/v1/transactions/{b.GetProperty("transactionId").GetString()}/cancel", null);
            Assert.Equal("CANCELLED", (await TransferTests.Json(r)).GetProperty("status").GetString());
        }
        Assert.Equal(tuBefore, await Balance(tu));
        Assert.Equal(lanBefore, await Balance(lan));
    }

    [Fact] // TC-TRF-07 (BR-35)
    public async Task Reasons_are_at_most_two_lines_without_links_or_otp()
    {
        var lan = await TransferTests.As(app, "0900000001");
        (string Key, long Amount, string? Note)[] cases = [("B:VCB:999901236789", 50_000_000, "nop tien tam giu"), ("B:TCB:999902458812", 3_000_000, null)];
        foreach (var (key, amount, note) in cases)
        {
            var (_, body) = await TransferTests.Submit(lan, key, amount, note);
            var reasons = body.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()!).ToList();
            Assert.InRange(reasons.Count, 1, 2);
            Assert.All(reasons, r => Assert.DoesNotMatch("(?i)http|www\\.|otp", r));
        }
    }

    [Fact] // NFR-06: the final assessment is audited, a preview is not
    public async Task Submit_writes_an_assessment_audit_row_and_preview_does_not()
    {
        var tu = await TransferTests.As(app, "0900000007");
        var session = (await TransferTests.Json(await tu.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();
        var input = new { recipientKey = "W:0900000002", amount = 70_000 };
        var rows = 0;
        await app.WithDbAsync(async db => rows = await db.AuditLogs.CountAsync());
        await tu.PostAsJsonAsync($"/v1/transfer-sessions/{session}/preview", input);
        await app.WithDbAsync(async db => Assert.Equal(rows, await db.AuditLogs.CountAsync()));

        var id = (await TransferTests.Json(await tu.PostAsJsonAsync($"/v1/transfer-sessions/{session}/submit", input))).GetProperty("transactionId").GetGuid();
        await app.WithDbAsync(async db =>
        {
            var row = await db.AuditLogs.SingleAsync(a => a.Action == "ASSESSMENT_FINAL" && a.EntityId == id);
            Assert.Equal("TRANSACTION", row.EntityType);
            Assert.Contains("\"decision\":\"ALLOW\"", row.Details);
        });
    }
}

public class FallbackAcceptanceTests(FailingEngineApp app) : IClassFixture<FailingEngineApp>
{
    [Fact] // TC-TRF-03: preview also gives GUARDIAN_REQUIRED, quickly
    public async Task Engine_down_preview_for_new_recipient_above_guardian_threshold_needs_guardian()
    {
        var lan = await TransferTests.As(app, "0900000001");
        var session = (await TransferTests.Json(await lan.PostAsync("/v1/transfer-sessions", null))).GetProperty("sessionId").GetGuid();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var r = await TransferTests.Json(await lan.PostAsJsonAsync($"/v1/transfer-sessions/{session}/preview", new { recipientKey = "B:VCB:999901236789", amount = 50_000_000 }));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(2));
        Assert.Equal("GUARDIAN_REQUIRED", r.GetProperty("decision").GetString());
    }

    [Fact] // TC-TRF-04
    public async Task Engine_down_for_a_known_recipient_is_warn_with_the_system_reason_and_no_guardian()
    {
        await TransferTests.As(app, "0900000001");
        await app.WithDbAsync(async db =>
        {
            var lan = await db.Users.FirstAsync(u => u.PersonaCode == "LAN");
            var khang = await db.Users.FirstAsync(u => u.PersonaCode == "KHANG");
            db.Transactions.Add(new Transaction
            {
                Type = "TRANSFER", SenderUserId = lan.Id, RecipientType = "WALLET", RecipientUserId = khang.Id, RecipientKey = "W:0900000002",
                Amount = 1_000_000, Status = "COMPLETED", CompletedAt = DateTimeOffset.UtcNow.AddDays(-40), CompletedVia = "PIN", IsSeed = true,
            });
            await db.SaveChangesAsync();
        });
        var lanClient = await TransferTests.As(app, "0900000001");
        var (_, body) = await TransferTests.Submit(lanClient, "W:0900000002", 50_000_000);
        Assert.Equal("WARN", body.GetProperty("decision").GetString());
        Assert.Contains("Hệ thống", body.GetProperty("reasons")[0].GetString());
        Assert.Equal("DRAFT", body.GetProperty("status").GetString());
    }
}
