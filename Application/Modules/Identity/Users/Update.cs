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
        var user = await context
            .Users.Include(x => x.UserRoles)
                .ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == command.Id, ct);

        if (user is null)
            return User.Errors.NotFound(command.Id);

        // The role the account holds decides its type; the form no longer offers the two apart.
        var roleName = user.UserRoles.Select(x => x.Role.Name).FirstOrDefault() ?? Role.Names.Student;
        var newType = User.TypeForRole(roleName);
        if (command.UserType is { } requested && requested != newType)
            return User.Errors.TypeMustMatchRole(roleName);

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
