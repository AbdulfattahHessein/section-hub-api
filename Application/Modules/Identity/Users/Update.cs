using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class Update(IAppDbContext context) : IResultRequestHandler<Update.Command>
{
    public sealed record Command(
        Guid Id,
        string Name,
        string? UniversityCode,
        UserType? UserType = null
    ) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
            RuleFor(x => x.UserType).IsInEnum().WithMessage("نوع المستخدم غير صالح.");
            RuleFor(x => x.UniversityCode).MaximumLength(50);
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var user = await context.Users.GetByIdAsync(command.Id, ct);

        var newType = command.UserType ?? user.UserType;

        string? code = command.UniversityCode?.Trim();
        if (string.IsNullOrWhiteSpace(code) && newType == UserType.Student)
        {
            return new ValidationError(
                "User.UniversityCodeRequired",
                "الكود الجامعي إجباري للطالب."
            );
        }
        if (!string.IsNullOrWhiteSpace(code) && code != user.UniversityCode)
        {
            if (await context.Users.AnyAsync(x => x.UniversityCode == code && x.Id != user.Id, ct))
                return User.Errors.UniversityCodeExists(code);
        }

        user.Name = command.Name.Trim();
        user.UniversityCode = string.IsNullOrWhiteSpace(code) ? null : code;
        user.UserType = newType;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
