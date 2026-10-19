using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.Courses;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(string Code, string Title, string Department, int AcademicLevel)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
            RuleFor(x => x.Title).NotEmpty().MaximumLength(256);
            RuleFor(x => x.Department).NotEmpty().MaximumLength(128);
            RuleFor(x => x.AcademicLevel).InclusiveBetween(1, 7);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var code = command.Code.Trim().ToUpperInvariant();

        if (await context.Courses.AnyAsync(x => x.Code == code, ct))
            return Course.Errors.DuplicateCode(code);

        var course = new Course
        {
            Code = code,
            Title = command.Title.Trim(),
            Department = command.Department.Trim(),
            AcademicLevel = command.AcademicLevel,
        };

        context.Courses.Add(course);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(course.Id);
    }
}
