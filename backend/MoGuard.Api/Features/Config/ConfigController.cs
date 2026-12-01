using Microsoft.AspNetCore.Mvc;

namespace MoGuard.Api.Features.Config;

[ApiController]
public class ConfigController(IConfiguration config) : ControllerBase
{
    // API Contract 3.1. Demo values from BR-11: wait 60s, reminder at second 30.
    // Outside demo mode the wait comes from the user's waitMinutes, so the effective* fields are null.
    [HttpGet("/v1/config")]
    public IActionResult Get()
    {
        var demo = config.GetValue<bool>("DEMO_MODE");
        return Ok(new
        {
            demoMode = demo,
            guardianWaitOptionsMinutes = new[] { 30, 60, 120 },
            effectiveGuardianWaitSeconds = demo ? 60 : (int?)null,
            effectiveReminderSeconds = demo ? 30 : (int?)null,
            approvalValidityMinutes = 15,
            selfConfirmValidityHours = 24,
            changeRequestAutoApplyHours = 48,
            chatMaxImages = 3,
            chatMaxImageBytes = 5242880,
            chatDailyLimit = 10,
            chatSubmitWaitSeconds = 8,
            storyMaxChars = 5000,
            storyMinChars = 30,
            storyWaitSeconds = 15,
            aiHoldCarryOverHours = 24,
            defaultStoryPrompts = Common.Ai.AiRules.DefaultStoryPrompts,
            previewDebounceMs = 500,
            notificationPollSeconds = 3,
        });
    }
}
