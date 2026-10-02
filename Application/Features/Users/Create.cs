using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Identity;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Users;

public sealed class Create(IAppDbContext context, IPasswordService passwords)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        string Name,
        string Email,
        string Password,
        string RoleName,
        string? UniversityCode
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(320);
            RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
            RuleFor(x => x.RoleName)
                .NotEmpty()
                .Must(r =>
                    r == Role.Names.Admin
                    || r == Role.Names.LeadInstructor
                    || r == Role.Names.TA
                    || r == Role.Names.Student
                )
                .WithMessage("الدور غير صالح.");
            RuleFor(x => x.UniversityCode).MaximumLength(50);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var email = command.Email.Trim().ToLowerInvariant();

        if (await context.Users.AnyAsync(x => x.Email == email, ct))
            return User.Errors.EmailExists(email);

        string? code = command.UniversityCode?.Trim();
        if (!string.IsNullOrWhiteSpace(code))
        {
            if (await context.Users.AnyAsync(x => x.UniversityCode == code, ct))
                return User.Errors.UniversityCodeExists(code);
        }
        else if (command.RoleName == Role.Names.Student)
        {
            return new ValidationError("User.UniversityCodeRequired", "الكود الجامعي إجباري للطالب.");
        }

        var role = await context.Roles.SingleOrDefaultAsync(x => x.Name == command.RoleName, ct);
        if (role is null)
            return Role.Errors.NotFoundByName(command.RoleName);

        var user = new User
        {
            Name = command.Name.Trim(),
            Email = email,
            PasswordHash = string.Empty,
            UniversityCode = string.IsNullOrWhiteSpace(code) ? null : code,
            IsActive = true,
        };
        user.PasswordHash = passwords.HashPassword(user, command.Password);
        user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });

        context.Users.Add(user);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(user.Id);
    }
}
