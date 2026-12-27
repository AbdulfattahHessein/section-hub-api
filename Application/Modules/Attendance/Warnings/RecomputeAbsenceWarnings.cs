using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Modules.Attendance.Attendance;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Attendance;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Warnings;

/// <summary>
/// Walks every student's own attendance and sends the warnings the numbers already justify.
/// </summary>
/// <remarks>
/// The live engine warns on the crossing, which only exists when a person marks a session. Data
/// that arrives another way — the demo seed, a bulk import, a correction — has no crossing, so
/// the students it pushes over the line are never told and the feed stays empty while the cards
/// name them. This pass closes that gap: it reads the same figures the watch list reads and
/// emits one warning per student per course at the level their rate has reached.
///
/// It is idempotent: a warning is keyed to the course offering, and one already on the student's
/// record at that level stops a second. Running it twice sends nothing the second time.
/// </remarks>
public sealed class RecomputeAbsenceWarnings(
    IAppDbContext context,
    AttendanceSettingsStore settings,
    INotificationDispatcher notifications
) : IResultRequestHandler<RecomputeAbsenceWarnings.Command, RecomputeAbsenceWarnings.Response>
{
    public sealed record Command(Guid? CourseOfferingId = null) : IResultRequest<Response>;

    public sealed record Response(
        int StudentsOverWarning,
        int StudentsOverDenial,
        int WarningsSent,
        int AlreadyWarned
    );

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        var attendanceSettings = await settings.GetAsync(ct);

        // The students who sit in a section of the courses in scope, with the section that is
        // theirs — a guest row counts toward their rate but does not decide whose section the
        // message names.
        var enrollments = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e =>
                command.CourseOfferingId == null
                || e.Section.CourseOfferingId == command.CourseOfferingId
            )
            .Select(e => new
            {
                e.StudentId,
                e.SectionId,
                e.Section.SectionNumber,
                OfferingId = e.Section.CourseOfferingId,
            })
            .ToListAsync(ct);

        if (enrollments.Count == 0)
            return new Response(0, 0, 0, 0);

        var offeringIds = enrollments.Select(e => e.OfferingId).Distinct().ToList();
        var studentIds = enrollments.Select(e => e.StudentId).Distinct().ToList();

        // One pass over the records in scope: the figures are the ones every screen shows.
        var tallies = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                studentIds.Contains(r.StudentId)
                && offeringIds.Contains(r.Session.Section.CourseOfferingId)
            )
            .GroupBy(r => new { OfferingId = r.Session.Section.CourseOfferingId, r.StudentId })
            .Select(g => new
            {
                g.Key.OfferingId,
                g.Key.StudentId,
                Marked = g.Count(),
                Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
            })
            .ToListAsync(ct);

        if (tallies.Count == 0)
            return new Response(0, 0, 0, 0);

        var tallyByKey = tallies.ToDictionary(x => (x.OfferingId, x.StudentId));

        // One query for what has already been sent, keyed the way this pass keys it.
        var alreadySent = await context
            .Notifications.AsNoTracking()
            .Where(n =>
                n.Type == NotificationType.Attendance
                && n.RelatedEntityType == nameof(CourseOffering)
                && n.RelatedEntityId != null
                && offeringIds.Contains(n.RelatedEntityId!.Value)
            )
            .Select(n => new
            {
                n.UserId,
                OfferingId = n.RelatedEntityId!.Value,
                n.Title,
            })
            .ToListAsync(ct);

        var sentKeys = alreadySent
            .Select(x => (x.UserId, x.OfferingId, x.Title))
            .ToHashSet();

        var teachingWeeksBySection = new Dictionary<Guid, int>();
        var staffBySection = await context
            .SectionStaff.AsNoTracking()
            .Select(s => new { s.SectionId, s.TA_UserId })
            .ToListAsync(ct);
        var staffLookup = staffBySection
            .GroupBy(s => s.SectionId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.TA_UserId).Distinct().ToList());

        var courseCodes = await context
            .CourseOfferings.AsNoTracking()
            .Where(o => offeringIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Course.Code })
            .ToDictionaryAsync(o => o.Id, o => o.Code, ct);

        var studentNames = await context
            .Users.AsNoTracking()
            .Where(u => studentIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Name })
            .ToDictionaryAsync(u => u.Id, u => u.Name, ct);

        var overWarning = 0;
        var overDenial = 0;
        var warningsSent = 0;
        var alreadyWarned = 0;

        foreach (var enrollment in enrollments)
        {
            if (!tallyByKey.TryGetValue((enrollment.OfferingId, enrollment.StudentId), out var tally))
                continue;

            if (!teachingWeeksBySection.TryGetValue(enrollment.SectionId, out var teachingWeeks))
            {
                teachingWeeks = await context.ForSectionsAsync([enrollment.SectionId], ct);
                teachingWeeksBySection[enrollment.SectionId] = teachingWeeks;
            }

            var percent = TermWeeks.AbsencePercent(tally.Absent, teachingWeeks, tally.Marked);
            if (percent < attendanceSettings.WarningAbsencePercent)
                continue;

            var isDenial = percent >= attendanceSettings.DenialAbsencePercent;
            if (isDenial)
                overDenial++;
            else
                overWarning++;

            var studentTitle = AttendanceNotificationText.StudentTitle(isDenial);
            if (sentKeys.Contains((enrollment.StudentId, enrollment.OfferingId, studentTitle)))
            {
                alreadyWarned++;
                continue;
            }

            var studentName = studentNames.GetValueOrDefault(enrollment.StudentId) ?? string.Empty;

            await notifications.NotifyAsync(
                enrollment.StudentId,
                NotificationType.Attendance,
                studentTitle,
                AttendanceNotificationText.Student(
                    courseCodes.GetValueOrDefault(enrollment.OfferingId, string.Empty),
                    enrollment.SectionNumber,
                    tally.Absent,
                    teachingWeeks,
                    percent,
                    isDenial
                ),
                enrollment.OfferingId,
                nameof(CourseOffering),
                ct
            );

            if (staffLookup.TryGetValue(enrollment.SectionId, out var staff) && staff.Count > 0)
            {
                await notifications.NotifyManyAsync(
                    staff,
                    NotificationType.Attendance,
                    AttendanceNotificationText.StaffTitle(isDenial),
                    AttendanceNotificationText.Staff(
                        studentName,
                        courseCodes.GetValueOrDefault(enrollment.OfferingId, string.Empty),
                        enrollment.SectionNumber,
                        tally.Absent,
                        teachingWeeks,
                        percent,
                        isDenial
                    ),
                    enrollment.OfferingId,
                    nameof(CourseOffering),
                    ct
                );
            }

            warningsSent++;
        }

        await context.SaveChangesAsync(ct);

        return new Response(overWarning, overDenial, warningsSent, alreadyWarned);
    }
}
