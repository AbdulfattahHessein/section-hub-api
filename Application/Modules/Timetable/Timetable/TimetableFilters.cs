using Domain.Modules.Sections;

namespace Application.Modules.Timetable.Timetable;

/// <summary>
/// Shared time predicates for timetable search.
/// Point-in-time uses a half-open interval [start, end) so back-to-back
/// slots never double-match at the boundary.
/// </summary>
/// <remarks>
/// One overload per entity, stating the same interval rule. The two types share no interface, and
/// introducing one on the domain purely to collapse two predicates into one generic body would buy
/// nothing at the call site — both overloads are the rule, written twice.
/// </remarks>
internal static class TimetableFilters
{
    public static IQueryable<SectionScheduleSlot> ApplyTimeFilter(
        this IQueryable<SectionScheduleSlot> query,
        TimeOnly? time,
        TimeOnly? start,
        TimeOnly? end
    )
    {
        if (time.HasValue)
            return query.Where(s => s.StartTime <= time.Value && time.Value < s.EndTime);
        if (start.HasValue && end.HasValue)
            return query.Where(s => s.StartTime < end.Value && start.Value < s.EndTime);
        return query;
    }

    public static IQueryable<ActualSectionSession> ApplyTimeFilter(
        this IQueryable<ActualSectionSession> query,
        TimeOnly? time,
        TimeOnly? start,
        TimeOnly? end
    )
    {
        if (time.HasValue)
            return query.Where(s => s.StartTime <= time.Value && time.Value < s.EndTime);
        if (start.HasValue && end.HasValue)
            return query.Where(s => s.StartTime < end.Value && start.Value < s.EndTime);
        return query;
    }
}
