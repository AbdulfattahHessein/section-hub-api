using Domain.Common;
using MediatR;

namespace Application.Common.CQRS;

public interface IResultRequestHandler<TRequest> : IRequestHandler<TRequest, Result>
    where TRequest : IResultRequest;

public interface IResultRequestHandler<TRequest, TResponse>
    : IRequestHandler<TRequest, Result<TResponse>>
    where TRequest : IResultRequest<TResponse>
    where TResponse : notnull;
