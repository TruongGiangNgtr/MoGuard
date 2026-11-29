using Microsoft.AspNetCore.Mvc;

namespace Guardian.Api.Features.Health;

[ApiController]
public class HealthController : ControllerBase
{
    [HttpGet("/health")]
    public IActionResult Get() => Ok(new { status = "ok" });
}
