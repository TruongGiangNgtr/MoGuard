using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Tests;

public class RiskEngineClientTests
{
    class Stub(string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Seen;
        public string? SeenBody;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Seen = request;
            SeenBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    static (HttpRiskEngineClient Client, Stub Stub) Make(string body)
    {
        var stub = new Stub(body);
        return (new HttpRiskEngineClient(new HttpClient(stub) { BaseAddress = new Uri("http://engine") }), stub);
    }

    [Fact]
    public async Task Chat_analyze_posts_to_internal_path_in_camel_case()
    {
        var (c, stub) = Make("""{"hasScamSignals":true,"signals":[{"type":"URGENCY","quote":"nhanh len"}],"summary":"s"}""");
        var res = await c.AnalyzeChatAsync(new(Guid.NewGuid(), null, "nhanh len"));
        Assert.Equal("/internal/v1/chat/analyze", stub.Seen!.RequestUri!.AbsolutePath);
        Assert.Contains("\"text\":\"nhanh len\"", stub.SeenBody);
        Assert.True(res.HasScamSignals);
        Assert.Equal("URGENCY", res.Signals[0].Type);
    }

    [Fact]
    public async Task Verify_prompts_reads_prompt_list()
    {
        var (c, stub) = Make("""{"prompts":[{"id":"OJ1","text":"q"}]}""");
        var res = await c.VerifyPromptsAsync(new("ONLINE_JOB"));
        Assert.Equal("/internal/v1/verify/prompts", stub.Seen!.RequestUri!.AbsolutePath);
        Assert.Equal("OJ1", res.Prompts[0].Id);
    }

    [Fact]
    public async Task Verify_analyze_reads_verdict_and_memory_features()
    {
        var (c, stub) = Make("""
            {"verdict":"SCAM_LIKELY","scenarioType":"ONLINE_JOB","signals":[{"type":"UPFRONT_PAYMENT","quote":"q"}],"guardianSummary":"g",
             "outcome":"GUARDIAN_REQUIRED","aiHold":true,"redWarning":true,"reasons":["r"],
             "memoryFeatures":{"purpose":"ONLINE_JOB","relation":"STRANGER","isRecurring":false,"scenarioType":"ONLINE_JOB"},
             "rulesApplied":["BR-37"],"engineVersion":"0.2.0"}
            """);
        var req = new VerifyAnalyzeRequest(Guid.NewGuid(), "ONLINE_JOB", new("story", []), new(20, 365),
            new(1_000_000, 5_000_000, "AI", null), new("B:TCB:999902458812", "BANK", 2_000_000, null, DateTimeOffset.UtcNow),
            [], [], new("AI_VERIFY", "NEW", 2_000_000, false, []), []);
        var res = await c.VerifyAnalyzeAsync(req);
        Assert.Equal("/internal/v1/verify/analyze", stub.Seen!.RequestUri!.AbsolutePath);
        Assert.Contains("\"memories\":[]", stub.SeenBody);
        Assert.Equal("SCAM_LIKELY", res.Verdict);
        Assert.True(res.AiHold);
        Assert.Equal("STRANGER", res.MemoryFeatures.Relation);
    }
}

public class SeedLoaderTests
{
    static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void Embedded_copy_matches_data_seed()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "data", "seed", "moguard-seed.json"))) dir = Path.GetDirectoryName(dir);
        if (dir is null) return; // data/ is not in the build context (Docker)
        var source = File.ReadAllBytes(Path.Combine(dir, "data", "seed", "moguard-seed.json"));
        using var embedded = typeof(SeedData).Assembly.GetManifestResourceStream("moguard-seed.json")!;
        using var ms = new MemoryStream();
        embedded.CopyTo(ms);
        Assert.Equal(source, ms.ToArray());
    }

    [Fact]
    public async Task Loads_personas_history_directory_and_memories_once()
    {
        await using var db = NewDb();
        var clock = new FakeClock { UtcNow = DateTimeOffset.Parse("2026-12-01T00:00:00Z") };
        await SeedData.RunAsync(db, clock);
        await SeedData.RunAsync(db, clock); // second run does nothing

        Assert.Equal(7, await db.Users.CountAsync());
        Assert.Equal(7, await db.ThresholdHistory.CountAsync());
        Assert.Equal(5, await db.GuardianLinks.CountAsync());
        Assert.True(await db.BankDirectoryAccounts.CountAsync() >= 40);
        Assert.Equal(5, await db.ContextMemories.CountAsync()); // data/seed-schema.md 5: LAN 1, THU 2, AN 1, BAO 1
        Assert.All(await db.Transactions.ToListAsync(), t => Assert.True(t.IsSeed && t.Status == "COMPLETED" && t.CompletedAt <= clock.UtcNow));
        var thu = await db.ProtectionSettings.SingleAsync(p => p.UserId == db.Users.Single(u => u.PersonaCode == "THU").Id);
        Assert.Equal("ON", thu.SafeMode);
        Assert.Equal("AI", thu.ThresholdSource);
    }
}
