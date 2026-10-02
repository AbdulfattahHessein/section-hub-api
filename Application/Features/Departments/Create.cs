using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Users;
using FluentValidation;

namespace Application.Features.Departments;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(string Name) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var department = new Department { Name = command.Name };

        context.Departments.Add(department);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(department.Id);
    }
}
