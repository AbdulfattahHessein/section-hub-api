using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.AcademicYears;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(string Name, DateTimeOffset StartDate, DateTimeOffset EndDate)
        : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty().MaximumLength(32);
            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.");
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var name = command.Name.Trim();

        if (await context.AcademicYears.AnyAsync(x => x.Name == name, ct))
            return AcademicYear.Errors.DuplicateName(name);

        var year = new AcademicYear
        {
            Name = name,
            StartDate = command.StartDate,
            EndDate = command.EndDate,
        };

        context.AcademicYears.Add(year);
        await context.SaveChangesAsync(ct);

        return new BaseResponse(year.Id);
    }
}
