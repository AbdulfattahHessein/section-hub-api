using Application.Authentication;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Domain.Common;
using Domain.Modules.Curriculum;
using Domain.Modules.Identity;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Dashboard;

/// <summary>
/// One agenda-row expansion: the curriculum content of (course offering, week)
/// plus this section's notices — shown to teachers and enrolled students alike.
/// Students only see published weeks and public resources; staff also see
/// drafts and private resources. No week / no access resolve to a null week
/// (not an error): sideshown as "no content yet" on the client.
/// </summary>
public sealed class GetWeekContent(IAppDbContext context, IUserContext userContext)
    : IResultRequestHandler<GetWeekContent.Query, GetWeekContent.Response>
{
    public sealed record Query(Guid SectionId, int WeekNumber) : IResultRequest<Response>;

    public sealed record ResourceDto(
        Guid Id,
        string Title,
        ResourceType ResourceType,
        string Url,
        bool IsPublic
    );

    public sealed record NoticeDto(string TaName, string Content, DateTimeOffset CreatedAt);

    public sealed record WeekDto(
        int WeekNumber,
        string Title,
        string? Objectives,
        bool IsPublished,
        List<ResourceDto> Resources,
        List<NoticeDto> Notices
    );

    public sealed record Response(WeekDto? Week);

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var me = userContext.UserId;
        var teaching = context.TeachingSectionIds(userContext); // Null = admin.

        // الوصول = يدرسك / يشرف عليك / مسكن فيه (إكسست واحد رخيص لكل حالة).
        var teachingAccess =
            userContext.IsAdmin
            || await teaching!.AnyAsync(t => t == query.SectionId, ct);
        var enrolledAccess = await context
            .SectionEnrollments.AnyAsync(e =>
                e.StudentId == me && e.SectionId == query.SectionId, ct
            );
        if (!teachingAccess && !enrolledAccess)
            return new Response(null);

        var canViewPrivate = await context.HasPermissionAsync(
            userContext,
            Permission.Permissions.CurriculumResources.ViewPrivate,
            ct
        );

        var offeringId = await context
            .Sections.Where(s => s.Id == query.SectionId)
            .Select(s => s.CourseOfferingId)
            .FirstOrDefaultAsync(ct);
        if (offeringId == Guid.Empty)
            return new Response(null);

        // غير المنشور يظهر للمعيد/المشرف/الأدمن فقط — الطالب لا يراه كأنه غير موجود.
        var week = await context
            .CurriculumWeeks.Where(w =>
                w.CourseOfferingId == offeringId
                && w.WeekNumber == query.WeekNumber
                && (w.IsPublished || teachingAccess)
            )
            .Select(w => new WeekDto(
                w.WeekNumber,
                w.Title,
                w.Objectives,
                w.IsPublished,
                w.Resources
                    .Where(r => r.IsPublic || canViewPrivate)
                    .Select(r => new ResourceDto(
                        r.Id,
                        r.Title,
                        r.ResourceType,
                        r.Url,
                        r.IsPublic
                    ))
                    .ToList(),
                new List<NoticeDto>() // تُملأ لاحقاً بالسؤال الثاني.
            ))
            .FirstOrDefaultAsync(ct);

        if (week is null)
            return new Response(null);

        // إعلانات هذا الأسبوع لهذا السكشن — أحدث ثلاثة.
        var notices = await context
            .SectionNotices.Where(n =>
                n.SectionId == query.SectionId
                && n.CurriculumWeek.WeekNumber == query.WeekNumber
            )
            .OrderByDescending(n => n.CreatedAt)
            .Take(3)
            .Select(n => new NoticeDto(n.TA.Name, n.Content, n.CreatedAt))            .ToListAsync(ct);

        return new Response(week with { Notices = notices });
    }
}
