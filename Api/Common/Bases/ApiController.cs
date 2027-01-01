using Application.Common.CQRS;
using Domain.Common;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Common.Bases;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public abstract class ApiController(IMediator mediator) : ControllerBase
{
    protected IMediator Mediator => mediator;

    [NonAction]
    public ActionResult<T> ApiResult<T>(Result<T> result)
        where T : notnull
    {
        return result.Match(OnSuccess, OnError);
    }

    [NonAction]
    public ActionResult ApiResult(Result result)
    {
        return result.Match(OnSuccess, OnError);
    }

    [NonAction]
    private OkObjectResult OnSuccess()
    {
        return Ok(ApiResponse.Success());
    }

    [NonAction]
    private OkObjectResult OnSuccess<T>(T value)
    {
        return Ok(ApiResponse.Success(value));
    }

    [NonAction]
    private ObjectResult OnError(Error error)
    {
        var response = ApiResponse.Failure(error.Description ?? error.Code, error.Code);

        return error switch
        {
            NotFoundError => new NotFoundObjectResult(response),
            ValidationError => new UnprocessableEntityObjectResult(response),
            UnauthorizedError => new UnauthorizedObjectResult(response),
            ForbiddenError => new ObjectResult(response)
            {
                StatusCode = StatusCodes.Status403Forbidden,
            },
            _ => new BadRequestObjectResult(response),
        };
    }

    [NonAction]
    public async Task<ActionResult<T>> HandleAsync<T>(
        IResultRequest<T> request,
        CancellationToken ct = default
    )
        where T : notnull => ApiResult(await mediator.Send(request, ct));

    [NonAction]
    public async Task<ActionResult> HandleAsync(
        IResultRequest request,
        CancellationToken ct = default
    ) => ApiResult(await mediator.Send(request, ct));

    [NonAction]
    public async Task<ActionResult> HandleNoContentAsync(
        IResultRequest request,
        CancellationToken ct = default
    ) => (await mediator.Send(request, ct)).Match<ActionResult>(NoContent, OnError);
}
