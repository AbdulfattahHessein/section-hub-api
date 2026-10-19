using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.AcademicYears;

public sealed class Update(IAppDbContext context) : IResultRequestHandler<Update.Command>
{
    public sealed record Command(
        Guid Id,
        string Name,
        DateTimeOffset StartDate,
        DateTimeOffset EndDate
    ) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty().MaximumLength(32);
            RuleFor(x => x.EndDate)
                .GreaterThan(x => x.StartDate)
                .WithMessage("تاريخ النهاية يجب أن يكون بعد تاريخ البداية.");
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        var year = await context.AcademicYears.GetByIdAsync(command.Id, ct);

        if (year.IsArchived)
            return AcademicYear.Errors.AlreadyArchived();

        var name = command.Name.Trim();
        if (name != year.Name && await context.AcademicYears.AnyAsync(x => x.Name == name, ct))
            return AcademicYear.Errors.DuplicateName(name);

        year.Name = name;
        year.StartDate = command.StartDate;
        year.EndDate = command.EndDate;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
