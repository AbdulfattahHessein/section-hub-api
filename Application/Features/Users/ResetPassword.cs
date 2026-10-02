using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;

namespace Application.Features.Users;

public sealed class ResetPassword(IAppDbContext context, IPasswordService passwords)
    : IResultRequestHandler<ResetPassword.Command, BaseResponse>
{
    public sealed record Command(Guid Id, string NewPassword) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        user.PasswordHash = passwords.HashPassword(user, command.NewPassword);

        await context.SaveChangesAsync(ct);

        return new BaseResponse(user.Id);
    }
}
