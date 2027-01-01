using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Modules.Attendance.Attendance;
using Application.Common.Formatting;
using Application.Database;
using Application.Services.Notifications;
using Domain.Modules.Attendance;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Warnings;

/// <summary>One course a student has crossed an absence line in, as the digest lists it.</summary>
public sealed record FlaggedCourse(
    Guid OfferingId,
    Guid SectionId,
    string CourseCode,
    string SectionNumber,
    int Absent,
    int TeachingWeeks,
    int Percent,
    bool IsDenial
);

/// <summary>
/// One student, one level, one message.
/// </summary>
/// <remarks>
/// A student sits in six sections, so six per-course notices said the same thing six times and
/// buried the one fact that matters — that the rate is over the line in all of them. The digest
/// is computed from the same records every screen reads, lists the courses by code, and is keyed
/// per student per level, so a second pass over unchanged attendance finds its own message and
/// sends nothing.
///
/// Both levels open the same way: the reader, then the courses and their rates, then what to do.
/// The denial differs in its closing sentence, not in its shape.
/// </remarks>
public static class AbsenceWarningDigest
{
    /// <summary>Arabic counts agree with their number: one course, two, three to ten, eleven and up.</summary>
    public static string Courses(int count) =>
        count switch
        {
            1 => "مقرر واحد",
            2 => "مقررين",
            <= 10 => $"{DisplayNumber.Of(count)} مقررات",
            _ => $"{DisplayNumber.Of(count)} مقرراً",
        };

    /// <summary>
    /// Course and section, then the rate: a course with several groups leaves the reader guessing
    /// which sheet to open unless the section is named, and the percent sign is the same one the
    /// pages and the printed sheet use.
    /// </summary>
    private static string Listing(IEnumerable<FlaggedCourse> courses) =>
        string.Join(
            " · ",
            courses
                .OrderBy(c => c.CourseCode, StringComparer.Ordinal)
                .ThenBy(c => c.SectionNumber, StringComparer.Ordinal)
                .Select(c =>
                    $"{c.CourseCode} — {c.SectionNumber} {DisplayNumber.Of(c.Percent)}%"
                )
        );

    public static string StudentTitle(bool isDenial) =>
        AttendanceNotificationText.StudentTitle(isDenial);

    public static string StudentMessage(IReadOnlyList<FlaggedCourse> courses, bool isDenial) =>
        $"بلغت نسبة غيابك في {Courses(courses.Count)}: {Listing(courses)}. "
        + (
            isDenial
                ? "وصلت لنطاق الحرمان — تواصل مع معيد السكشن فوراً وراجع كشف الحضور."
                : "راجع كشف الحضور."
        );

    /// <summary>The staff copy names whose absence it is, so one TA's feed stays readable.</summary>
    public static string StaffTitle(bool isDenial, string studentName) =>
        (isDenial ? "إنذار حرمان" : "إنذار غياب") + $" — {studentName}";

    public static string StaffMessage(
        string studentName,
        IReadOnlyList<FlaggedCourse> courses,
        bool isDenial
    ) =>
        $"بلغت نسبة غياب {studentName} في {Courses(courses.Count)}: {Listing(courses)}. "
        + (isDenial ? "وصل لنطاق الحرمان — راجع كشف الحضور." : "راجع كشف الحضور.");

    /// <summary>
    /// Recomputes one student's flagged courses from the records and sends what is not already in
    /// their feed. A mark that is not saved yet — the live engine runs inside the marking handler,
    /// before its SaveChanges — is passed as a delta so the message counts it.
    /// </summary>
    public static async Task<StudentDigest> SendForStudentAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        AttendanceSettings settings,
        Guid studentId,
        Guid? pendingOfferingId = null,
        bool pendingIsNew = false,
        bool pendingWasAbsent = false,
        CancellationToken ct = default
    )
    {
        var enrollments = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId)
            .Select(e => new
            {
                e.SectionId,
                e.Section.SectionNumber,
                OfferingId = e.Section.CourseOfferingId,
                TermStart = e.Section.CourseOffering.Term.StartDate,
            })
            .ToListAsync(ct);

        if (enrollments.Count == 0)
            return StudentDigest.Empty;

        var offeringIds = enrollments.Select(e => e.OfferingId).Distinct().ToList();

        var tallies = await context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == studentId
                && offeringIds.Contains(r.Session.Section.CourseOfferingId)
            )
            .GroupBy(r => new { OfferingId = r.Session.Section.CourseOfferingId })
            .Select(g => new
            {
                g.Key.OfferingId,
                Marked = g.Count(),
                Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
            })
            .ToListAsync(ct);

        if (tallies.Count == 0 && pendingOfferingId is null)
            return StudentDigest.Empty;

        var tallyByOffering = tallies.ToDictionary(x => x.OfferingId);

        var courseCodes = await context
            .CourseOfferings.AsNoTracking()
            .Where(o => offeringIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Course.Code })
            .ToDictionaryAsync(o => o.Id, o => o.Code, ct);

        var teachingWeeksBySection = new Dictionary<Guid, int>();
        var flagged = new List<FlaggedCourse>();

        foreach (var enrollment in enrollments)
        {
            tallyByOffering.TryGetValue(enrollment.OfferingId, out var tally);
            var marked = tally?.Marked ?? 0;
            var absent = tally?.Absent ?? 0;

            // The mark this call rides on top of, counted once, for its own course only.
            if (pendingOfferingId == enrollment.OfferingId)
            {
                marked += pendingIsNew ? 1 : 0;
                absent += 1 - (pendingWasAbsent ? 1 : 0);
            }

            if (marked == 0)
                continue;

            if (!teachingWeeksBySection.TryGetValue(enrollment.SectionId, out var teachingWeeks))
            {
                teachingWeeks = await context.ForSectionsAsync([enrollment.SectionId], ct);
                teachingWeeksBySection[enrollment.SectionId] = teachingWeeks;
            }

            var percent = TermWeeks.AbsencePercent(absent, teachingWeeks, marked);
            if (percent < settings.WarningAbsencePercent)
                continue;

            flagged.Add(
                new FlaggedCourse(
                    enrollment.OfferingId,
                    enrollment.SectionId,
                    courseCodes.GetValueOrDefault(enrollment.OfferingId, string.Empty),
                    enrollment.SectionNumber,
                    absent,
                    teachingWeeks,
                    percent,
                    percent >= settings.DenialAbsencePercent
                )
            );
        }

        if (flagged.Count == 0)
            return StudentDigest.Empty;

        var studentName =
            await context
                .Users.AsNoTracking()
                .Where(u => u.Id == studentId)
                .Select(u => u.Name)
                .FirstOrDefaultAsync(ct)
            ?? string.Empty;

        // The term the earliest flagged course belongs to: what "already told them this term"
        // is measured against, so a new term warns again.
        var termStart = enrollments
            .Where(e => flagged.Any(f => f.OfferingId == e.OfferingId))
            .Select(e => e.TermStart)
            .DefaultIfEmpty(DateTimeOffset.MinValue)
            .Min();

        // One read of what is already in feeds since the term began, keyed the way this sends.
        var alreadySent = await context
            .Notifications.AsNoTracking()
            .Where(n =>
                n.Type == NotificationType.Attendance
                && n.RelatedEntityType == nameof(Section)
                && n.CreatedAtUtc >= termStart
            )
            .Select(n => new { n.UserId, n.Title })
            .ToListAsync(ct);

        var sentKeys = alreadySent.Select(x => (x.UserId, x.Title)).ToHashSet();

        var sent = 0;
        var alreadyWarned = 0;
        var studentSent = false;
        var studentStanding = false;

        foreach (var level in new[] { false, true })
        {
            var atLevel = flagged.Where(f => f.IsDenial == level).ToList();
            if (atLevel.Count == 0)
                continue;

            var title = StudentTitle(level);
            if (sentKeys.Contains((studentId, title)))
            {
                alreadyWarned++;
                studentStanding = true;
                continue;
            }

            // The section the message opens: the worst rate, so the sheet it leads to is the
            // one that needs looking at first.
            var anchor = atLevel
                .OrderByDescending(f => f.Percent)
                .ThenBy(f => f.CourseCode, StringComparer.Ordinal)
                .First();

            await notifications.NotifyAsync(
                studentId,
                NotificationType.Attendance,
                title,
                StudentMessage(atLevel, level),
                anchor.SectionId,
                nameof(Section),
                ct
            );

            sentKeys.Add((studentId, title));
            sent++;
            studentSent = true;
        }

        var staff = await context
            .SectionStaff.AsNoTracking()
            .Where(s => flagged.Select(f => f.SectionId).Contains(s.SectionId))
            .Select(s => new { s.SectionId, s.TA_UserId })
            .ToListAsync(ct);

        foreach (var staffUser in staff.Select(s => s.TA_UserId).Distinct())
        {
            // Each TA hears about the courses they actually staff, not the student's whole term.
            var theirSections = staff
                .Where(s => s.TA_UserId == staffUser)
                .Select(s => s.SectionId)
                .ToHashSet();

            foreach (var level in new[] { false, true })
            {
                var atLevel = flagged
                    .Where(f => f.IsDenial == level && theirSections.Contains(f.SectionId))
                    .ToList();
                if (atLevel.Count == 0)
                    continue;

                var title = StaffTitle(level, studentName);
                if (sentKeys.Contains((staffUser, title)))
                {
                    alreadyWarned++;
                    continue;
                }

                var anchor = atLevel
                    .OrderByDescending(f => f.Percent)
                    .ThenBy(f => f.CourseCode, StringComparer.Ordinal)
                    .First();

                await notifications.NotifyAsync(
                    staffUser,
                    NotificationType.Attendance,
                    title,
                    StaffMessage(studentName, atLevel, level),
                    anchor.SectionId,
                    nameof(Section),
                    ct
                );

                sentKeys.Add((staffUser, title));
                sent++;
            }
        }

        return new StudentDigest(
            flagged,
            sent,
            alreadyWarned,
            flagged.Any(f => f.IsDenial),
            flagged.Any(f => !f.IsDenial),
            studentSent,
            studentStanding
        );
    }
}

/// <summary>What one student's pass produced.</summary>
public sealed record StudentDigest(
    IReadOnlyList<FlaggedCourse> Flagged,
    int Sent,
    int AlreadyWarned,
    bool OverDenial,
    bool OverWarning,
    /// <summary>The student's own message went out in this pass.</summary>
    bool StudentSent = false,
    /// <summary>The student's own message was already standing.</summary>
    bool StudentStanding = false
)
{
    public static readonly StudentDigest Empty = new([], 0, 0, false, false);
}
