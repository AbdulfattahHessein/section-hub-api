using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using FluentValidation;

namespace Application.Features.Departments;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string Name, Guid? ParentId)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var department = await context.Departments.GetByIdAsync(command.Id, ct);

        department.Name = command.Name;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(command.Id);
    }
}
