using Application.Common.Pagination;
using Domain.Common;
using MediatR;

namespace Application.Common.CQRS;

public interface IResultRequest : IRequest<Result>;

public interface IResultRequest<TResult> : IRequest<Result<TResult>>
    where TResult : notnull;

public record PagedRequest<TResponse> : IResultRequest<PagedList<TResponse>>
    where TResponse : notnull
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
}
