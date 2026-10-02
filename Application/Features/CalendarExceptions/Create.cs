using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.CalendarExceptions;

public sealed class Create(IAppDbContext context)
    : IResultRequestHandler<Create.Command, BaseResponse>
{
    public sealed record Command(
        Guid TermId,
        DateOnly Date,
        string Reason,
        CalendarExceptionScope Scope
    ) : IResultRequest<BaseResponse>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.TermId).NotEmpty();
            RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
            RuleFor(x => x.Scope).IsInEnum();
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context.Terms.SingleOrDefaultAsync(x => x.Id == command.TermId, ct);

        if (term is null)
            return Term.Errors.NotFound(command.TermId);

        if (
            await context.AcademicCalendarExceptions.AnyAsync(
                x => x.TermId == command.TermId && x.Date == command.Date,
                ct
            )
        )
            return AcademicCalendarException.Errors.DuplicateDate();

        var exception = new AcademicCalendarException
        {
            TermId = term.Id,
            Date = command.Date,
            Reason = command.Reason.Trim(),
            Scope = command.Scope,
        };

        context.AcademicCalendarExceptions.Add(exception);

        // إلغاء تلقائي للجلسات المجدولة في هذا اليوم داخل نفس الترم.
        var sectionIds = await context
            .CourseOfferings.Where(o => o.TermId == term.Id)
            .Join(
                context.Sections,
                o => o.Id,
                s => s.CourseOfferingId,
                (o, s) => s.Id
            )
            .ToListAsync(ct);

        await context
            .ActualSectionSessions.Where(x =>
                sectionIds.Contains(x.SectionId)
                && x.Date == command.Date
                && x.Status == SessionStatus.Scheduled
            )
            .ExecuteUpdateAsync(
                x =>
                    x.SetProperty(s => s.Status, SessionStatus.CancelledDueToHoliday).SetProperty(
                        s => s.ChangeReason,
                        $"إجازة رسمية: {command.Reason.Trim()}"
                    ),
                ct
            );

        await context.SaveChangesAsync(ct);

        return new BaseResponse(exception.Id);
    }
}
