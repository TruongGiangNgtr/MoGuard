using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MoGuard.Api.Common.Persistence;

namespace MoGuard.Tests;

// Runs only when TEST_PG is set to a connection string of an empty PostgreSQL database (the in-memory database used
// elsewhere has no transactions or row locks). Example:
//   docker run -d -p 55432:5432 -e POSTGRES_PASSWORD=test -e POSTGRES_DB=moguard_test postgres:16
//   TEST_PG="Host=localhost;Port=55432;Database=moguard_test;Username=postgres;Password=test"
public sealed class PgFactAttribute : FactAttribute
{
    public PgFactAttribute() { if (Environment.GetEnvironmentVariable("TEST_PG") is null) Skip = "TEST_PG is not set"; }
}

public class PgApp : TestApp
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        var cs = Environment.GetEnvironmentVariable("TEST_PG");
        if (cs is null) return;
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<DbContextOptions<AppDbContext>>();
            s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            s.AddDbContext<AppDbContext>(o => o.UseNpgsql(cs).UseSnakeCaseNamingConvention());
        });
    }

    public async Task ResetAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
    }
}

public class PostgresRaceTests : IClassFixture<PgApp>
{
    const string Khang = "W:0900000002";
    readonly PgApp _app;

    public PostgresRaceTests(PgApp app) => _app = app;

    static HttpRequestMessage ConfirmReq(string id, Guid key) =>
        new(HttpMethod.Post, $"/v1/transactions/{id}/confirm") { Content = JsonContent.Create(new { pin = "111111" }), Headers = { { "Idempotency-Key", key.ToString() } } };

    [PgFact]
    public async Task Confirm_and_cancel_at_the_same_time_never_disagree_with_the_final_status()
    {
        await _app.ResetAsync();
        var tu = await TransferTests.As(_app, "0900000007");
        var rounds = int.Parse(Environment.GetEnvironmentVariable("TEST_PG_ROUNDS") ?? "40");
        for (var i = 0; i < rounds; i++)
        {
            var (_, body) = await TransferTests.Submit(tu, Khang, 10_000);
            var id = body.GetProperty("transactionId").GetString()!;
            var confirm = tu.SendAsync(ConfirmReq(id, Guid.NewGuid()));
            var cancel = tu.PostAsync($"/v1/transactions/{id}/cancel", null);
            await Task.WhenAll(confirm, cancel);

            var final = (await TransferTests.Json(await tu.GetAsync($"/v1/transactions/{id}"))).GetProperty("status").GetString();
            var confirmed = confirm.Result.StatusCode == HttpStatusCode.OK;
            var cancelled = cancel.Result.StatusCode == HttpStatusCode.OK;
            Assert.True(confirmed ^ cancelled, $"round {i}: confirm={confirm.Result.StatusCode} cancel={cancel.Result.StatusCode}");
            Assert.Equal(confirmed ? "COMPLETED" : "CANCELLED", final);
        }
    }

    [PgFact]
    public async Task Parallel_confirms_with_the_same_key_debit_once_and_overdraft_is_refused()
    {
        await _app.ResetAsync();
        var tu = await TransferTests.As(_app, "0900000007");
        var before = (await TransferTests.Json(await tu.GetAsync("/v1/me"))).GetProperty("balance").GetInt64();

        var (_, body) = await TransferTests.Submit(tu, Khang, 100_000);
        var id = body.GetProperty("transactionId").GetString()!;
        var key = Guid.NewGuid();
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => tu.SendAsync(ConfirmReq(id, key))));
        Assert.All(replies, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var balances = await Task.WhenAll(replies.Select(async r => (await TransferTests.Json(r)).GetProperty("balance").GetInt64()));
        Assert.All(balances, b => Assert.Equal(before - 100_000, b));
        Assert.Equal(before - 100_000, (await TransferTests.Json(await tu.GetAsync("/v1/me"))).GetProperty("balance").GetInt64());

        // Two transfers that together exceed the balance: exactly one may succeed.
        var left = before - 100_000;
        var ids = new List<string>();
        for (var i = 0; i < 2; i++)
        {
            var (_, big) = await TransferTests.Submit(tu, Khang, left - 1_000);
            var bigId = big.GetProperty("transactionId").GetString()!;
            if (big.GetProperty("status").GetString() == "DRAFT") // WARN: "Vẫn chuyển" first
                Assert.Equal(HttpStatusCode.OK, (await tu.PostAsync($"/v1/transactions/{bigId}/proceed", null)).StatusCode);
            ids.Add(bigId);
        }
        var both = await Task.WhenAll(ids.Select(t => tu.SendAsync(ConfirmReq(t, Guid.NewGuid()))));
        Assert.Equal(1, both.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, both.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(1_000, (await TransferTests.Json(await tu.GetAsync("/v1/me"))).GetProperty("balance").GetInt64());
    }
}
