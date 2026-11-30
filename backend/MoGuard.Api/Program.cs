using MoGuard.Api.BackgroundJobs;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using MoGuard.Api.RiskEngine;
using Microsoft.EntityFrameworkCore;

// Local dev only: load backend/.env (searches parent folders). Existing env vars win.
// Must run before CreateBuilder so the env-var configuration provider sees the values.
if (string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase))
{
    try { DotNetEnv.Env.NoClobber().TraversePath().Load(); }
    catch (FileNotFoundException) { /* no .env file: rely on real environment variables */ }
}

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// Render provides PORT.
if (config["PORT"] is { Length: > 0 } port) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.AddControllers().ConfigureApiBehaviorOptions(o =>
    o.InvalidModelStateResponseFactory = ctx =>
    {
        var fields = ctx.ModelState.Where(e => e.Value!.Errors.Count > 0)
            .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray());
        throw new ApiException("VALIDATION_ERROR", 400, "Dữ liệu gửi lên không hợp lệ.", fields);
    });

builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(
    config["DB_CONNECTION_STRING"] ?? throw new InvalidOperationException("DB_CONNECTION_STRING is missing.")).UseSnakeCaseNamingConvention());
builder.Services.AddJwtAuth(config);
builder.Services.AddSingleton<IClock, SystemClock>();
if (config["RISK_ENGINE_URL"] is { Length: > 0 } engineUrl)
    builder.Services.AddHttpClient<IRiskEngineClient, HttpRiskEngineClient>(c =>
    {
        c.BaseAddress = new Uri(engineUrl);
        c.Timeout = Timeout.InfiniteTimeSpan; // per-endpoint timeouts live in RiskEngineTimeouts
        c.DefaultRequestHeaders.Add("X-Internal-Key", config["INTERNAL_KEY"]);
    });
else
    builder.Services.AddSingleton<IRiskEngineClient, MockRiskEngineClient>();
builder.Services.AddScoped<MoGuard.Api.Features.Transfers.TransferService>();
builder.Services.AddScoped<MoGuard.Api.Features.Protection.ProtectionService>();
builder.Services.AddHostedService<TimerJob>();

var origins = (config["CORS_ORIGINS"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
    });
    c.AddSecurityRequirement(doc => new Microsoft.OpenApi.OpenApiSecurityRequirement
    {
        [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("Bearer", doc)] = [],
    });
});

var app = builder.Build();

if (config.GetValue<bool>("SEED_ON_START"))
    using (var scope = app.Services.CreateScope())
        await SeedData.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Services.GetRequiredService<IClock>());

app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program;
