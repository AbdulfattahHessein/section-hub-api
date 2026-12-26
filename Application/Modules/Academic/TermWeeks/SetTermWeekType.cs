using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Academic.TermWeeks;

/// <summary>
/// Mark one week of the term as a teaching week, an exam, a holiday or a review.
/// The week must exist in the term: a 13-week term has no week 14 to label.
/// </summary>
public sealed class SetTermWeekType(IAppDbContext context)
    : IResultRequestHandler<SetTermWeekType.Command, Guid>
{
    public sealed record Command(Guid TermId, int WeekNumber, TermWeekType Type)
        : IResultRequest<Guid>;

    /// <summary>Request body: the week is in the route, so only the type comes from the client.</summary>
    public sealed record Body(TermWeekType Type);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.WeekNumber).GreaterThan(0);
            RuleFor(x => x.Type).IsInEnum();
        }
    }

    public async Task<Result<Guid>> Handle(Command command, CancellationToken ct = default)
    {
        var term = await context.Terms.FirstOrDefaultAsync(x => x.Id == command.TermId, ct);
        if (term is null) return Term.Errors.NotFound(command.TermId);

        var week = TermCalendar
            .Weeks(term.StartDate, term.EndDate)
            .FirstOrDefault(w => w.Number == command.WeekNumber);
        if (week is null) return TermWeek.Errors.NotFound(command.TermId, command.WeekNumber);

        var row = await context.TermWeeks.FirstOrDefaultAsync(
            x => x.TermId == command.TermId && x.WeekNumber == command.WeekNumber,
            ct
        );

        if (row is null)
        {
            row = new TermWeek
            {
                TermId = command.TermId,
                WeekNumber = command.WeekNumber,
                StartDate = week.Start,
                EndDate = week.End,
                Type = command.Type,
            };
            context.TermWeeks.Add(row);
        }
        else
        {
            row.Type = command.Type;
            row.StartDate = week.Start;
            row.EndDate = week.End;
        }

        await context.SaveChangesAsync(ct);
        return row.Id;
    }
}
