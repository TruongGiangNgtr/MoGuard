using Microsoft.AspNetCore.Mvc;
using MoGuard.Api.Common.Auth;
using MoGuard.Api.Common.Errors;
using MoGuard.Api.Common.Persistence;
using MoGuard.Api.Common.Time;
using MoGuard.Api.RiskEngine;

namespace MoGuard.Api.Features.Console;

// API Contract 3.12. The Developer Console is read without a wallet login, so the evaluation is public; only the reset needs the admin key.
[ApiController]
public class ConsoleController(IRiskEngineClient engine, AppDbContext db, IClock clock) : ControllerBase
{
    // The engine result as it is. Before a real measurement every number is null.
    [HttpGet("/v1/console/evaluation")]
    public async Task<IActionResult> Evaluation(CancellationToken ct)
    {
        try { return Ok(await engine.EvaluationAsync(ct)); }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            throw new ApiException("RISK_ENGINE_UNAVAILABLE", 502, "Chưa đọc được kết quả đánh giá từ Risk Engine.");
        }
    }

    // FR-CON-03: only by hand, with the admin key. Everything runs in one database transaction (Data Model 7).
    [HttpPost("/v1/admin/demo-reset")]
    [RequireAdminKey]
    public async Task<IActionResult> DemoReset(CancellationToken ct)
    {
        var (transactions, notifications) = await SeedData.ResetAsync(db, clock, ct);
        return Ok(new { resetAt = clock.UtcNow, deleted = new { transactions, notifications } });
    }
}
