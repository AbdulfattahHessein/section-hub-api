using Application.Authentication;
using Application.Database;
using Application.Database.Extensions;
using Domain.Modules.Sections;

namespace Application.Features.Sections;

/// <summary>
/// فلاتر مشتركة بين كل استعلامات سرد السكاشن (GetAll / GetStats)
/// عشان السرد والعدّادات يفضلوا متزامنين على نفس مجموعة السكاشن.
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

        // سكاشن ليها ميعاد في القاعة المحددة.
        if (q.VenueId.HasValue)
            sections = sections.Where(x =>
                x.ScheduleSlots.Any(sl => sl.VenueId == q.VenueId.Value)
            );

        // سكاشن فيها المعيد المحدد (أساسي أو مساعد).
        if (q.TAUserId.HasValue)
            sections = sections.Where(x => x.Staff.Any(st => st.TA_UserId == q.TAUserId.Value));

        // حالة الامتلاء: المسكّنين بالسعة الكلية.
        if (q.IsFull.HasValue)
            sections = q.IsFull.Value
                ? sections.Where(x => x.Enrollments.Count() >= x.MaxCapacity)
                : sections.Where(x => x.Enrollments.Count() < x.MaxCapacity);

        // سكوب بالعلاقة: سكاشن أنا فيها — بدون أسماء أدوار.
        var scope = context.RelatedSectionIds(userContext);
        if (scope is not null)
            sections = sections.Where(x => scope.Contains(x.Id));

        return sections;
    }
}
