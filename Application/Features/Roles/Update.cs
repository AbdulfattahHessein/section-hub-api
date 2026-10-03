using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Roles;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string Name, string? Description, bool CanEnroll, bool CanTeach, bool CanLead)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(64);
            RuleFor(x => x.Description).MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var role = await context.Roles.GetByIdAsync(command.Id, ct);

        var name = command.Name.Trim();
        if (name != role.Name && await context.Roles.AnyAsync(x => x.Name == name, ct))
            return Role.Errors.DuplicateName(name);

        role.Name = name;
        role.Description = command.Description?.Trim();
        role.CanEnroll = command.CanEnroll;
        role.CanTeach = command.CanTeach;
        role.CanLead = command.CanLead;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(role.Id);
    }
}
