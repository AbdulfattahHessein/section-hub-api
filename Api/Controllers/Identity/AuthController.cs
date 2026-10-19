using Api.Common.Bases;
using Application.Authentication;
using Application.Modules.Identity.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Api.Controllers.Identity;

[Route("api/auth")]
public sealed class AuthController(IMediator mediator, ICookieService cookieService)
    : ApiController(mediator)
{
    [AllowAnonymous]
    [EnableRateLimiting("login")] // stricter window than the global limiter
    [HttpPost("login")]
    public async Task<ActionResult<Login.Response>> Login(
        Login.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPost("logout")]
    public ActionResult Logout()
    {
        cookieService.DeleteToken();
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<GetMe.Response>> Me(CancellationToken ct) =>
        await HandleAsync(new GetMe.Query(), ct);

    [HttpPost("change-password")]
    public async Task<ActionResult> ChangePassword(
        ChangePassword.Command command,
        CancellationToken ct
    ) => await HandleNoContentAsync(command, ct);
}
