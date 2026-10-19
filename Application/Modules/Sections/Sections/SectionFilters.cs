using Application.Authentication;
using Application.Database;
using Application.Database.Extensions;
using Domain.Modules.Sections;

namespace Application.Modules.Sections.Sections;

/// <summary>
/// Shared filters for every section listing query (GetAll / GetStats)
/// so the list and its counters stay in sync on the same section set.
/// </summary>
internal interface ISectionFilter
{
    Guid? CourseOfferingId { get; }
    Guid? TermId { get; }
    string? SearchTerm { get; }
    Guid? VenueId { get; }
    Guid? TAUserId { get; }
    bool? IsFull { get; }
}

internal static class SectionFilter
{
    public static IQueryable<Section> ApplyFilters(
        this IQueryable<Section> sections,
        ISectionFilter q,
        IAppDbContext context,
        IUserContext userContext
    )
    {
        if (q.CourseOfferingId.HasValue)
            sections = sections.Where(x => x.CourseOfferingId == q.CourseOfferingId.Value);
        if (q.TermId.HasValue)
            sections = sections.Where(x => x.CourseOffering.TermId == q.TermId.Value);

        if (!string.IsNullOrWhiteSpace(q.SearchTerm))
            sections = sections.SearchBy(
                q.SearchTerm,
                x => x.SectionNumber,
                x => x.CourseOffering.Course.Code,
                x => x.CourseOffering.Course.Title
            );

        // Sections with a slot in the selected venue.
        if (q.VenueId.HasValue)
            sections = sections.Where(x =>
                x.ScheduleSlots.Any(sl => sl.VenueId == q.VenueId.Value)
            );

        // Sections staffed with the selected TA (primary or support).
        if (q.TAUserId.HasValue)
            sections = sections.Where(x => x.Staff.Any(st => st.TA_UserId == q.TAUserId.Value));

        // Fullness: enrolled count equals capacity.
        if (q.IsFull.HasValue)
            sections = q.IsFull.Value
                ? sections.Where(x => x.Enrollments.Count() >= x.MaxCapacity)
                : sections.Where(x => x.Enrollments.Count() < x.MaxCapacity);

        // Relation-based scope: sections I belong to — no role names.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sections = sections.Where(x => scope.Contains(x.Id));

        return sections;
    }
}
