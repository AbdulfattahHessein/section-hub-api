using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Courses;

public sealed class Update(IAppDbContext context)
    : IResultRequestHandler<Update.Command, BaseResponse>
{
    public sealed record Command(
        Guid Id,
        string Code,
        string Title,
        string Department,
        int AcademicLevel
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Department).NotEmpty().MaximumLength(128);
            RuleFor(x => x.AcademicLevel).InclusiveBetween(1, 7);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var course = await context.Courses.GetByIdAsync(command.Id, ct);

        var code = command.Code.Trim().ToUpperInvariant();
        if (code != course.Code && await context.Courses.AnyAsync(x => x.Code == code, ct))
            return Course.Errors.DuplicateCode(code);

        course.Code = code;
        course.Title = command.Title.Trim();
        course.Department = command.Department.Trim();
        course.AcademicLevel = command.AcademicLevel;

        await context.SaveChangesAsync(ct);

        return new BaseResponse(course.Id);
    }
}
