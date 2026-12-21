using Application.Database;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Academic;

/// <summary>
/// Single place that knows how to walk any entity graph back to its academic year.
/// Keeps every Command's ResolveAcademicYearIdAsync() a one-liner.
/// Returns null when the source row does not exist (handler returns NotFound).
/// </summary>
public static class AcademicYearResolver
{
    public static Task<Guid?> FromYearAsync(IAppDbContext db, Guid yearId, CancellationToken ct) =>
        db
            .AcademicYears.Where(y => y.Id == yearId)
            .Select(y => (Guid?)y.Id)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromTermAsync(IAppDbContext db, Guid termId, CancellationToken ct) =>
        db
            .Terms.Where(t => t.Id == termId)
            .Select(t => (Guid?)t.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromOfferingAsync(
        IAppDbContext db,
        Guid offeringId,
        CancellationToken ct
    ) =>
        db
            .CourseOfferings.Where(o => o.Id == offeringId)
            .Select(o => (Guid?)o.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromSectionAsync(
        IAppDbContext db,
        Guid sectionId,
        CancellationToken ct
    ) =>
        db
            .Sections.Where(s => s.Id == sectionId)
            .Select(s => (Guid?)s.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromSessionAsync(
        IAppDbContext db,
        Guid sessionId,
        CancellationToken ct
    ) =>
        db
            .ActualSectionSessions.Where(s => s.Id == sessionId)
            .Select(s => (Guid?)s.Section.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromScheduleSlotAsync(
        IAppDbContext db,
        Guid slotId,
        CancellationToken ct
    ) =>
        db
            .SectionScheduleSlots.Where(s => s.Id == slotId)
            .Select(s => (Guid?)s.Section.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromCurriculumWeekAsync(
        IAppDbContext db,
        Guid weekId,
        CancellationToken ct
    ) =>
        db
            .CurriculumWeeks.Where(w => w.Id == weekId)
            .Select(w => (Guid?)w.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromCurriculumResourceAsync(
        IAppDbContext db,
        Guid resourceId,
        CancellationToken ct
    ) =>
        db
            .CurriculumResources.Where(r => r.Id == resourceId)
            .Select(r => (Guid?)r.CurriculumWeek.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromAssessmentItemAsync(
        IAppDbContext db,
        Guid itemId,
        CancellationToken ct
    ) =>
        db
            .AssessmentItems.Where(i => i.Id == itemId)
            .Select(i => (Guid?)i.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromBonusRecordAsync(
        IAppDbContext db,
        Guid bonusId,
        CancellationToken ct
    ) =>
        db
            .StudentBonusRecords.Where(b => b.Id == bonusId)
            .Select(b => (Guid?)b.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromNoticeAsync(
        IAppDbContext db,
        Guid noticeId,
        CancellationToken ct
    ) =>
        db
            .SectionNotices.Where(n => n.Id == noticeId)
            .Select(n => (Guid?)n.Section.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);

    public static Task<Guid?> FromSwapRequestAsync(
        IAppDbContext db,
        Guid requestId,
        CancellationToken ct
    ) =>
        db
            .SwapRequests.Where(r => r.Id == requestId)
            .Select(r => (Guid?)r.CourseOffering.Term.AcademicYearId)
            .SingleOrDefaultAsync(ct);
}
