using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Roles;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(string Name, string? Description, bool CanEnroll, bool CanTeach, bool CanLead)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(64);
            RuleFor(x => x.Description).MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var name = command.Name.Trim();

        if (await context.Roles.AnyAsync(x => x.Name == name, ct))
            return Role.Errors.DuplicateName(name);

        var role = new Role
        {
            Name = name,
            Description = command.Description?.Trim(),
            CanEnroll = command.CanEnroll,
            CanTeach = command.CanTeach,
            CanLead = command.CanLead,
        };

        context.Roles.Add(role);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(role.Id);
    }
}
