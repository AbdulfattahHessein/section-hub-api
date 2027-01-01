using Api.Common.Bases;
using Application.Authentication;
using Application.Modules.Identity.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Infrastructure.Security;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers.Identity;

[Route("api/auth")]
public sealed class AuthController(IMediator mediator, LoginAttemptLimiter loginLimiter)
    : ApiController(mediator)
{
    [AllowAnonymous]
    [EnableRateLimiting("login")] // stricter window than the global limiter
    [HttpPost("login")]
    public async Task<ActionResult<Login.Response>> Login(
        Login.Command command,
        CancellationToken ct
    )
    {
        // Throttle on the account being attempted, not only on the caller's address:
        // one NAT must not let a single user's fumbles lock out the whole building.
        if (!loginLimiter.TryAcquire(command.Email))
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new { message = "too many requests, please slow down" }
            );

        return await HandleAsync(command, ct);
    }

    /// <summary>Rotates the refresh cookie into a new access token.</summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<Refresh.Response>> Refresh(CancellationToken ct) =>
        await HandleAsync(new Refresh.Command(), ct);

    // Logout must clear the cookies even when the token is already invalid or
    // expired: otherwise the browser keeps sending a stale cookie forever.
    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<ActionResult> Logout(CancellationToken ct) =>
        await HandleNoContentAsync(new Logout.Command(), ct);

    [HttpGet("me")]
    public async Task<ActionResult<GetMe.Response>> Me(CancellationToken ct) =>
        await HandleAsync(new GetMe.Query(), ct);

    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(
        ChangePassword.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command, ct);
}
