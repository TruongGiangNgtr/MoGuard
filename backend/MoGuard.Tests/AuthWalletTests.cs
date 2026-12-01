using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;

namespace MoGuard.Tests;

// The app with an in-memory database, so Phase 1 endpoints run without PostgreSQL.
public class TestApp : WebApplicationFactory<Program>
{
    public TestApp()
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", "test-secret-test-secret-test-secret-123");
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", "Host=localhost;Database=x");
    }

    // In-memory settings beat environment variables and a developer's backend/.env, so DEMO_MODE is what each test class says.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["DEMO_MODE"] = "false" }));
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<DbContextOptions<AppDbContext>>();
            s.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            var dbName = Guid.NewGuid().ToString();
            s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
        });
    }

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        await SeedData.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), new SystemClock());
    }
}

public class AuthWalletTests : IClassFixture<TestApp>
{
    readonly TestApp _app;
    readonly HttpClient _http;

    public AuthWalletTests(TestApp app)
    {
        _app = app;
        _http = app.CreateClient();
    }

    static async Task<JsonElement> Json(HttpResponseMessage r) => JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    static async Task AssertError(HttpResponseMessage r, HttpStatusCode status, string code)
    {
        Assert.Equal(status, r.StatusCode);
        Assert.Equal(code, (await Json(r)).GetProperty("error").GetProperty("code").GetString());
    }

    Task<HttpResponseMessage> Register(string phone, string dob = "1995-04-12", string pin = "123456") =>
        _http.PostAsJsonAsync("/v1/auth/register", new { phone, fullName = "Nguyễn Văn A", dateOfBirth = dob, pin });

    async Task<string> LoginToken(string phone, string pin)
    {
        await _app.SeedAsync();
        var r = await _http.PostAsJsonAsync("/v1/auth/login", new { phone, pin });
        r.EnsureSuccessStatusCode();
        return (await Json(r)).GetProperty("token").GetString()!;
    }

    HttpRequestMessage Authed(HttpMethod method, string url, string token)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }

    [Fact]
    public async Task Register_gives_token_and_100m_grant()
    {
        var r = await Register("0911111111");
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var body = await Json(r);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("token").GetString()));
        Assert.Equal(100_000_000, body.GetProperty("user").GetProperty("balance").GetInt64());
    }

    [Fact]
    public async Task Register_same_phone_twice_is_409()
    {
        await Register("0922222222");
        await AssertError(await Register("0922222222"), HttpStatusCode.Conflict, "PHONE_ALREADY_REGISTERED");
    }

    [Fact]
    public async Task Register_under_18_is_422() =>
        await AssertError(await Register("0933333333", dob: $"{DateTime.UtcNow.Year - 10}-01-01"),
            HttpStatusCode.UnprocessableEntity, "UNDER_AGE");

    [Fact]
    public async Task Register_pin_must_be_6_digits() =>
        await AssertError(await Register("0944444444", pin: "12345"), HttpStatusCode.BadRequest, "VALIDATION_ERROR");

    [Fact]
    public async Task Persona_LAN_logs_in_and_sees_balance()
    {
        var token = await LoginToken("0900000001", "111111");
        var me = await Json(await _http.SendAsync(Authed(HttpMethod.Get, "/v1/me", token)));
        Assert.Equal("Nguyễn Thị Lan", me.GetProperty("fullName").GetString());
        Assert.InRange(me.GetProperty("balance").GetInt64(), 200_000_000, long.MaxValue); // seed history, data/seed-schema.md
        Assert.Equal("ON", me.GetProperty("safeMode").GetString());
        var history = await Json(await _http.SendAsync(Authed(HttpMethod.Get, "/v1/me/transactions", token)));
        Assert.True(history.GetProperty("items").GetArrayLength() > 1);
    }

    [Fact]
    public async Task Login_wrong_pin_is_401()
    {
        await _app.SeedAsync();
        await AssertError(await _http.PostAsJsonAsync("/v1/auth/login", new { phone = "0900000001", pin = "000000" }),
            HttpStatusCode.Unauthorized, "INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task Me_without_token_is_401_with_error_body() =>
        await AssertError(await _http.GetAsync("/v1/me"), HttpStatusCode.Unauthorized, "UNAUTHORIZED");

    [Fact]
    public async Task Bank_lookup_returns_name_and_hides_scenario_data()
    {
        var token = await LoginToken("0900000001", "111111");
        var r = await _http.SendAsync(Authed(HttpMethod.Get,
            "/v1/recipients/lookup?type=BANK&bankCode=VCB&accountNumber=999901236789", token));
        var body = (await Json(r)).GetProperty("recipient");
        Assert.Equal("TRAN VAN BINH", body.GetProperty("displayName").GetString());
        Assert.Equal("•••• 6789", body.GetProperty("maskedAccount").GetString());
        var raw = body.GetRawText().ToLowerInvariant();
        Assert.DoesNotContain("scenario", raw);
        Assert.DoesNotContain("category", raw);
    }

    [Fact]
    public async Task Unknown_recipient_is_404()
    {
        var token = await LoginToken("0900000001", "111111");
        await AssertError(await _http.SendAsync(Authed(HttpMethod.Get,
            "/v1/recipients/lookup?type=WALLET&phone=0999999999", token)), HttpStatusCode.NotFound, "RECIPIENT_NOT_FOUND");
    }

    [Fact]
    public async Task Qr_decode_returns_recipient_amount_and_note()
    {
        var token = await LoginToken("0900000001", "111111");
        var req = Authed(HttpMethod.Post, "/v1/qr/decode", token);
        req.Content = JsonContent.Create(new { payload = "GQR|1|B|VCB|999901236789|50000000|nop tien tam giu" });
        var body = await Json(await _http.SendAsync(req));
        Assert.Equal("B:VCB:999901236789", body.GetProperty("recipient").GetProperty("recipientKey").GetString());
        Assert.Equal(50_000_000, body.GetProperty("amount").GetInt64());
        Assert.Equal("nop tien tam giu", body.GetProperty("note").GetString());
    }

    [Fact]
    public async Task Qr_decode_bad_payload_is_400()
    {
        var token = await LoginToken("0900000001", "111111");
        var req = Authed(HttpMethod.Post, "/v1/qr/decode", token);
        req.Content = JsonContent.Create(new { payload = "hello" });
        await AssertError(await _http.SendAsync(req), HttpStatusCode.BadRequest, "VALIDATION_ERROR");
    }
}
