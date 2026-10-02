using Api.Common.Bases;
using Application.Authentication;
using Application.Features.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Identity;

[Route("api/auth")]
public sealed class AuthController(IMediator mediator, ICookieService cookieService)
    : ApiController(mediator)
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<Login.Response>> Login(
        Login.Command command,
        CancellationToken ct
    ) => await HandleAsync(command, ct);

    [HttpPost("logout")]
    public ActionResult Logout()
    {
        cookieService.DeleteToken();
        return Ok(Api.Common.ApiResponses.Success("تم تسجيل الخروج."));
    }

    [HttpGet("me")]
    public async Task<ActionResult<GetMe.Response>> Me(CancellationToken ct) =>
        await HandleAsync(new GetMe.Query(), ct);
}
