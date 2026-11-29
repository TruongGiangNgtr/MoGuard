using Microsoft.AspNetCore.Mvc;

namespace MoGuard.Api.Features.Health;

[ApiController]
public class HealthController : ControllerBase
{
    [HttpGet("/health")]
    public IActionResult Get() => Ok(new { status = "ok" });
}
