using System.Linq.Expressions;
using Application.Authentication;
using Application.Common.CQRS;
using Application.Common.Pagination;
using Application.Database;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sections;

public sealed class GetAll(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetAll.Query, PagedList<GetAll.Response>>
{
    /// <summary>Paged + same filters as GetStats (search / venue / TA / fullness).</summary>
    public sealed record Query(
        Guid? CourseOfferingId,
        Guid? TermId,
        string? SearchTerm,
        Guid? VenueId,
        Guid? TAUserId,
        bool? IsFull
    ) : PagedRequest<Response>, ISectionFilter;

    public sealed record StaffDto(Guid TA_UserId, string TA_Name, bool IsPrimary);

    public sealed record SlotDto(
        Guid VenueId,
        string VenueName,
        DayOfWeek DayOfWeek,
        TimeOnly StartTime,
        TimeOnly EndTime
    );

    public sealed record Response
    {
        public required Guid Id { get; init; }
        public required Guid CourseOfferingId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required Guid TermId { get; init; }
        public required TermType TermType { get; init; }
        public required string AcademicYearName { get; init; }

        /// <summary>The term's own dates, so a session form can offer its generated weeks.</summary>
        public DateTimeOffset TermStartDate { get; init; }
        public DateTimeOffset TermEndDate { get; init; }
        public required string SectionNumber { get; init; }
        public required int MaxCapacity { get; init; }
        public int Enrolled { get; init; }
        public List<StaffDto> Staff { get; init; } = [];
        public List<SlotDto> Slots { get; init; } = [];
        public int ScheduleSlotsCount { get; init; }
    }

    /// <summary>
    /// Single-row projection (GetById). The paged list uses the two-step load below
    /// because EF mis-materialises collection projections under pagination.
    /// </summary>
    public static Expression<Func<Section, Response>> Selector =>
        s => new Response
        {
            Id = s.Id,
            CourseOfferingId = s.CourseOfferingId,
            CourseCode = s.CourseOffering.Course.Code,
            CourseTitle = s.CourseOffering.Course.Title,
            TermId = s.CourseOffering.TermId,
            TermType = s.CourseOffering.Term.TermType,
            AcademicYearName = s.CourseOffering.Term.AcademicYear.Name,
            TermStartDate = s.CourseOffering.Term.StartDate,
            TermEndDate = s.CourseOffering.Term.EndDate,
            SectionNumber = s.SectionNumber,
            MaxCapacity = s.MaxCapacity,
            Enrolled = s.Enrollments.Count(),
            Staff = s
                .Staff.Select(st => new StaffDto(st.TA_UserId, st.TA.Name, st.IsPrimary))
                .ToList(),
            Slots = s
                .ScheduleSlots.OrderBy(sl => sl.DayOfWeek)
                .ThenBy(sl => sl.StartTime)
                .Select(sl => new SlotDto(
                    sl.VenueId,
                    sl.Venue.Name,
                    sl.DayOfWeek,
                    sl.StartTime,
                    sl.EndTime
                ))
                .ToList(),
            ScheduleSlotsCount = s.ScheduleSlots.Count,
        };

    public async Task<Result<PagedList<Response>>> Handle(
        Query query,
        CancellationToken ct = default
    )
    {
        // The page is selected with scalars only. Projecting the collections in the
        // same paged query made EF mis-materialise them (rows with a slot came back
        // empty depending on the page order), so they are loaded for the page's ids
        // afterwards and stitched here.
        var page = await context
            .Sections.ApplyFilters(query, context, userContext)
            .OrderBy(x => x.SectionNumber)
            .ThenBy(x => x.Id)
            .Select(x => new
            {
                x.Id,
                x.CourseOfferingId,
                CourseCode = x.CourseOffering.Course.Code,
                CourseTitle = x.CourseOffering.Course.Title,
                TermId = x.CourseOffering.TermId,
                TermType = x.CourseOffering.Term.TermType,
                AcademicYearName = x.CourseOffering.Term.AcademicYear.Name,
                TermStartDate = x.CourseOffering.Term.StartDate,
                TermEndDate = x.CourseOffering.Term.EndDate,
                x.SectionNumber,
                x.MaxCapacity,
                Enrolled = x.Enrollments.Count(),
                ScheduleSlotsCount = x.ScheduleSlots.Count,
            })
            .ToPagedListAsync(query.Page, query.PageSize, ct);

        var ids = page.Items.Select(x => x.Id).ToList();

        var staff = await context
            .SectionStaff.Where(s => ids.Contains(s.SectionId))
            .Select(s => new
            {
                s.SectionId,
                s.TA_UserId,
                TA_Name = s.TA.Name,
                s.IsPrimary,
            })
            .ToListAsync(ct);

        var slots = await context
            .SectionScheduleSlots.Where(s => ids.Contains(s.SectionId))
            .Select(s => new
            {
                s.SectionId,
                s.VenueId,
                VenueName = s.Venue.Name,
                s.DayOfWeek,
                s.StartTime,
                s.EndTime,
            })
            .ToListAsync(ct);

        var items = page
            .Items.Select(x => new Response
            {
                Id = x.Id,
                CourseOfferingId = x.CourseOfferingId,
                CourseCode = x.CourseCode,
                CourseTitle = x.CourseTitle,
                TermId = x.TermId,
                TermType = x.TermType,
                AcademicYearName = x.AcademicYearName,
                TermStartDate = x.TermStartDate,
                TermEndDate = x.TermEndDate,
                SectionNumber = x.SectionNumber,
                MaxCapacity = x.MaxCapacity,
                Enrolled = x.Enrolled,
                Staff = staff
                    .Where(s => s.SectionId == x.Id)
                    .Select(s => new StaffDto(s.TA_UserId, s.TA_Name, s.IsPrimary))
                    .ToList(),
                Slots = slots
                    .Where(s => s.SectionId == x.Id)
                    .OrderBy(s => s.DayOfWeek)
                    .ThenBy(s => s.StartTime)
                    .Select(s => new SlotDto(
                        s.VenueId,
                        s.VenueName,
                        s.DayOfWeek,
                        s.StartTime,
                        s.EndTime
                    ))
                    .ToList(),
                ScheduleSlotsCount = x.ScheduleSlotsCount,
            })
            .ToList();

        return new PagedList<Response>(
            items,
            page.Pagination.TotalCount,
            page.Pagination.PageNumber,
            page.Pagination.PageSize
        );
    }
}
