using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Identity.Users;

public sealed class Create(IAppDbContext context, IPasswordService passwords)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        string Name,
        string Email,
        string Password,
        string RoleName,
        UserType? UserType,
        string? UniversityCode
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
            RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
            RuleFor(x => x.RoleName).NotEmpty().WithMessage("الدور غير صالح.");
            RuleFor(x => x.UserType).IsInEnum().WithMessage("نوع المستخدم غير صالح.");
            RuleFor(x => x.UniversityCode).MaximumLength(50);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var email = command.Email.Trim().ToLowerInvariant();

        if (await context.Users.AnyAsync(x => x.Email == email, ct))
            return User.Errors.EmailExists(email);

        var role = await context.Roles.SingleOrDefaultAsync(x => x.Name == command.RoleName, ct);
        if (role is null)
            return Role.Errors.NotFoundByName(command.RoleName);

        // The role decides the type; a request that says otherwise is a client bug, not a choice.
        var type = User.TypeForRole(role.Name);
        if (command.UserType is { } requested && requested != type)
            return User.Errors.TypeMustMatchRole(role.Name);

        string? code = command.UniversityCode?.Trim();
        if (string.IsNullOrWhiteSpace(code) && type == UserType.Student)
        {
            return new ValidationError(
                "User.UniversityCodeRequired",
                "الكود الجامعي إجباري للطالب."
            );
        }
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (await context.Users.AnyAsync(x => x.UniversityCode == code, ct))
                return User.Errors.UniversityCodeExists(code);
        }

        var user = new User
        {
            Name = command.Name.Trim(),
            Email = email,
            PasswordHash = string.Empty,
            UniversityCode = string.IsNullOrWhiteSpace(code) ? null : code,
            IsActive = true,
            UserType = type,
        };
        user.PasswordHash = passwords.HashPassword(user, command.Password);
        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        context.Users.Add(user);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(user.Id);
    }
}
