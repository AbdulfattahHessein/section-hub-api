using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Swaps.Requests;

/// <summary>
/// What the caller may exchange: each of their enrolled sections, with the sibling
/// sections of the same offering they could ask to move to. One call fills the form,
/// so the client never has to guess an offering from a section id.
/// </summary>
public sealed class GetOptions(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetOptions.Query, List<GetOptions.Response>>
{
    public sealed record Query : IResultRequest<List<Response>>;

    public sealed record SectionOption(
        Guid SectionId,
        string SectionNumber,
        int Enrolled,
        int MaxCapacity,
        int? DayOfWeek,
        string? StartTime,
        string? EndTime,
        string? VenueName
    );

    public sealed record Response(
        Guid SectionId,
        string SectionNumber,
        Guid CourseOfferingId,
        string CourseCode,
        string CourseTitle,
        List<SectionOption> OtherSections
    );

    public async Task<Result<List<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        var me = userContext.UserId;

        var mine = await context
            .SectionEnrollments.Where(e => e.StudentId == me)
            .Select(e => new
            {
                e.SectionId,
                e.Section.CourseOfferingId,
                e.Section.SectionNumber,
                Code = e.Section.CourseOffering.Course.Code,
                Title = e.Section.CourseOffering.Course.Title,
            })
            .ToListAsync(ct);

        if (mine.Count == 0)
            return new List<Response>();

        var offeringIds = mine.Select(x => x.CourseOfferingId).Distinct().ToList();

        var sections = await context
            .Sections.Where(s => offeringIds.Contains(s.CourseOfferingId))
            .Select(s => new
            {
                s.Id,
                s.SectionNumber,
                s.CourseOfferingId,
                s.MaxCapacity,
                Enrolled = s.Enrollments.Count(),
            })
            .ToListAsync(ct);

        // The weekly slot is what a student recognises a section by, so the picker
        // carries it: earliest slot first when a section meets more than once.
        var sectionIds = sections.Select(s => s.Id).ToList();

        var slots = await context
            .SectionScheduleSlots.Where(sl => sectionIds.Contains(sl.SectionId))
            .OrderBy(sl => sl.DayOfWeek)
            .ThenBy(sl => sl.StartTime)
            .Select(sl => new
            {
                sl.SectionId,
                sl.DayOfWeek,
                sl.StartTime,
                sl.EndTime,
                VenueName = sl.Venue.Name,
            })
            .ToListAsync(ct);

        var slotBySection = slots
            .GroupBy(sl => sl.SectionId)
            .ToDictionary(g => g.Key, g => g.First());

        return mine
            .Select(m => new Response(
                m.SectionId,
                m.SectionNumber,
                m.CourseOfferingId,
                m.Code,
                m.Title,
                sections
                    .Where(s => s.CourseOfferingId == m.CourseOfferingId && s.Id != m.SectionId)
                    .OrderBy(s => s.SectionNumber)
                    .Select(s =>
                    {
                        slotBySection.TryGetValue(s.Id, out var slot);
                        return new SectionOption(
                            s.Id,
                            s.SectionNumber,
                            s.Enrolled,
                            s.MaxCapacity,
                            slot is null ? null : (int)slot.DayOfWeek,
                            slot?.StartTime.ToString("HH:mm"),
                            slot?.EndTime.ToString("HH:mm"),
                            slot?.VenueName
                        );
                    })
                    .ToList()
            ))
            .OrderBy(r => r.CourseCode)
            .ToList();
    }
}
