using Application.Authentication;
using Database.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Admin;

/// <summary>
/// One-shot admin switch for the demo wipe-and-reseed, because the flag file the app watches on
/// startup is not being picked up on the host. Admin only, one run at a time, and it says who ran
/// it in the log. Remove this controller once the reset has been done.
/// </summary>
[Route("api/admin/demo-reset")]
public sealed class DemoResetController(
    IServiceProvider services,
    IUserContext userContext,
    ILogger<DemoResetController> logger
) : ControllerBase
{
    /// <summary>One run at a time: a second caller is refused instead of racing the first.</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    [HttpPost]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        if (!userContext.IsAuthenticated || !userContext.IsAdmin)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "للمدير فقط." });

        if (!Gate.Wait(0))
            return StatusCode(StatusCodes.Status409Conflict, new { message = "التهيئة شغالة بالفعل." });

        try
        {
            logger.LogWarning(
                "Demo reset requested by {User} ({UserId}) at {At:O}",
                userContext.FullName ?? "unknown",
                userContext.UserId,
                DateTimeOffset.UtcNow
            );

            var app = new ApplicationBuilder(services);
            var done = await app.ApplyDemoDataResetAsync(force: true);

            logger.LogWarning(
                "Demo reset finished for {UserId}: {Result}",
                userContext.UserId,
                done ? "wiped and reseeded" : "failed - see the log"
            );

            return Ok(new { done });
        }
        finally
        {
            Gate.Release();
        }
    }
}
