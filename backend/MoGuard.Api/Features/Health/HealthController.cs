using Microsoft.AspNetCore.Mvc;

namespace MoGuard.Api.Features.Health;

[ApiController]
public class HealthController : ControllerBase
{
    [AcceptVerbs("GET", "HEAD", Route = "/health")] // UptimeRobot probes with HEAD
    public IActionResult Get() => Ok(new { status = "ok" });
}
