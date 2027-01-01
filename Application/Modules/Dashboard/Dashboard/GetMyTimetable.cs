using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;

namespace Application.Modules.Dashboard.Dashboard;

/// <summary>
/// The student's whole week in one call: the same rows the day agenda builds, grouped by date.
/// </summary>
/// <remarks>
/// The timetable page used to ask for seven days one after another, which is seven round trips to
/// draw one grid. The rows come from <see cref="AgendaBuilder"/> — the same builder the day view
/// uses — so a day read here and the same day read alone cannot disagree.
///
/// The window is seven consecutive days from <c>start</c> (today when it is omitted), because the
/// page's grid is a week, not a calendar week: the client decides which seven days it is showing
/// and gets exactly those.
/// </remarks>
public sealed class GetMyTimetable(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetMyTimetable.Query, GetMyTimetable.Response>
{
    public const int DayCount = 7;

    public sealed record Query(DateOnly? Start) : IResultRequest<Response>;

    public sealed record DayDto(DateOnly Date, List<AgendaBuilder.Row> Rows);

    public sealed record Response(DateOnly Start, DateOnly End, List<DayDto> Days);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var start = query.Start ?? DateOnly.FromDateTime(DateTime.Now);

        // Strictly the caller's own sections: the same scope the day agenda uses.
        var scope = context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => e.SectionId);

        var days = new List<DayDto>(DayCount);

        for (var offset = 0; offset < DayCount; offset++)
        {
            var date = start.AddDays(offset);
            var rows = await AgendaBuilder.BuildAsync(context, scope, date, me, ct);
            days.Add(new DayDto(date, rows));
        }

        return new Response(start, start.AddDays(DayCount - 1), days);
    }
}
