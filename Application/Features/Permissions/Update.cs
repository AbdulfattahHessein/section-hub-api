using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Permissions;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string DisplayName, string Resource, string Action)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(128);
            RuleFor(x => x.Resource).NotEmpty().MaximumLength(64);
            RuleFor(x => x.Action).NotEmpty().MaximumLength(64);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var permission = await context.Permissions.GetByIdAsync(command.Id, ct);

        // الاسم الكودي لا يتغير حتى لا تنكسر الـ policies التي تشير إليه.
        permission.DisplayName = command.DisplayName.Trim();
        permission.Resource = command.Resource.Trim();
        permission.Action = command.Action.Trim();

        await context.SaveChangesAsync(ct);

        return new BaseResponse(permission.Id);
    }
}
