using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Guardian.Tests;

public class ApiSmokeTests : IClassFixture<WebApplicationFactory<Program>>
{
    readonly HttpClient _http;

    public ApiSmokeTests(WebApplicationFactory<Program> factory)
    {
        Environment.SetEnvironmentVariable("JWT_SECRET", "test-secret-test-secret-test-secret-123");
        Environment.SetEnvironmentVariable("DB_CONNECTION_STRING", "Host=localhost;Database=x");
        Environment.SetEnvironmentVariable("DEMO_MODE", "true");
        _http = factory.CreateClient();
    }

    [Fact]
    public async Task Health_returns_200() =>
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/health")).StatusCode);

    [Fact]
    public async Task Config_returns_demo_values()
    {
        using var doc = JsonDocument.Parse(await _http.GetStringAsync("/v1/config"));
        Assert.True(doc.RootElement.GetProperty("demoMode").GetBoolean());
        Assert.Equal(60, doc.RootElement.GetProperty("effectiveGuardianWaitSeconds").GetInt32());
    }
}
