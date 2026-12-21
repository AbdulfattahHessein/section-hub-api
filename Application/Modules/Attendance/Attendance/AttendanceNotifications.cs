using System.Globalization;
using Application.Common.Attendance;
using Application.Database;
using Application.Services.Notifications;
using Domain.Modules.Attendance;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

/// <summary>
/// The words attendance rules send out: a guest student's own TA learns where their student
/// actually sat (SRS §7.4), and a student is warned when their absence rate first reaches the
/// policy line (SRS §14: إنذار غياب).
/// </summary>
/// <remarks>
/// Both calls run inside the marking handler's unit of work and before its
/// <c>SaveChangesAsync</c>, so the intent commits with the mark it describes and the outbox
/// delivers it afterwards.
/// </remarks>
internal static class AttendanceNotifications
{
    /// <summary>
    /// A student attended a section that is not their own. The guest record is migrated to the
    /// student's home section, so the people who own that student — the home section's staff —
    /// are the ones told, and the message names the section actually attended and who recorded it.
    /// </summary>
    public static async Task GuestAttendanceRecordedAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        ActualSectionSession session,
        AttendanceRecord record,
        Guid recordedByUserId,
        CancellationToken ct
    )
    {
        if (record.HomeSectionId is not { } homeSectionId)
            return;

        var homeStaff = await context
            .SectionStaff.Where(staff => staff.SectionId == homeSectionId)
            .Select(staff => staff.TA_UserId)
            .Distinct()
            .ToListAsync(ct);

        // A section without staff has nobody to tell; the record itself is already migrated.
        if (homeStaff.Count == 0)
            return;

        var attendedSectionNumber = await context
            .Sections.Where(section => section.Id == session.SectionId)
            .Select(section => section.SectionNumber)
            .SingleAsync(ct);

        var studentName = await context
            .Users.Where(user => user.Id == record.StudentId)
            .Select(user => user.Name)
            .SingleAsync(ct);

        var recordedByName = await context
            .Users.Where(user => user.Id == recordedByUserId)
            .Select(user => user.Name)
            .SingleAsync(ct);

        await notifications.NotifyManyAsync(
            homeStaff,
            NotificationType.Attendance,
            "حضور طالب كضيف",
            $"حضر {studentName} كضيف في سكشن {attendedSectionNumber} مع {recordedByName}،"
                + " وسُجّل الحضور في سجله.",
            record.Id,
            nameof(AttendanceRecord),
            ct
        );
    }

    /// <summary>
    /// Warns the student — and the staff of the section they attend — the first time their absence
    /// rate reaches <see cref="AttendancePolicy.WarningAbsencePercent"/> and not again: the check
    /// is on the crossing, which needs no "already warned" flag to stay quiet on later absences.
    /// </summary>
    public static async Task WarnIfAbsenceCrossedAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        AttendanceSettings settings,
        ActualSectionSession session,
        AttendanceRecord record,
        bool wasAbsent,
        bool isNewRecord,
        CancellationToken ct
    )
    {
        var offeringId = session.Section.CourseOfferingId;

        // Only an absence can push the rate up. A present or excused mark leaves the crossing
        // where it was, and the two counts below cost a round trip each.
        if (record.Status != AttendanceStatus.Absent)
            return;

        // The student's marked sessions in this course. A guest row is the student's only
        // row for that week (enforced when marking), so it counts exactly once.
        var ownRecords = context
            .AttendanceRecords.Countable()
            .Where(r =>
                r.StudentId == record.StudentId
                && r.Session.Section.CourseOfferingId == offeringId
            );

        var marked = await ownRecords.CountAsync(ct);
        var absent = await ownRecords.CountAsync(r => r.Status == AttendanceStatus.Absent, ct);

        // The counts are the records as they stand, so the mark about to be saved is the delta on
        // top of them: a new record adds a session, and the status change moves the absences.
        var crossedDenial = AttendancePolicy.CrossesLine(
            marked,
            absent,
            isNewRecord,
            wasAbsent,
            isAbsentNow: true,
            settings.DenialAbsencePercent
        );
        var crossedWarning = AttendancePolicy.CrossesLine(
            marked,
            absent,
            isNewRecord,
            wasAbsent,
            isAbsentNow: true,
            settings.WarningAbsencePercent
        );

        if (!crossedWarning && !crossedDenial)
            return;

        // A single mark can jump both lines at once; the severe one is what the student reads.
        var isDenial = crossedDenial;

        var markedAfter = marked + (isNewRecord ? 1 : 0);
        var absentAfter = absent + 1 - (wasAbsent ? 1 : 0);

        var studentName = await context
            .Users.Where(user => user.Id == record.StudentId)
            .Select(user => user.Name)
            .SingleAsync(ct);

        var sectionNumber = session.Section.SectionNumber;
        var percent = Math.Round(AttendancePolicy.AbsencePercent(absentAfter, markedAfter));
        var message =
            $"بلغت نسبة غيابك في سكشن {sectionNumber} {percent.ToString(CultureInfo.InvariantCulture)}%"
            + $" ({absentAfter.ToString(CultureInfo.InvariantCulture)} من"
            + $" {markedAfter.ToString(CultureInfo.InvariantCulture)} جلسة)."
            + (isDenial ? " وصلت لنطاق الحرمان — تواصل مع معيد السكشن فوراً." : "");

        await notifications.NotifyAsync(
            record.StudentId,
            NotificationType.Attendance,
            isDenial ? "إنذار حرمان" : "تنبيه غياب",
            message,
            record.Id,
            nameof(AttendanceRecord),
            ct
        );

        var staff = await context
            .SectionStaff.Where(entry => entry.SectionId == session.SectionId)
            .Select(entry => entry.TA_UserId)
            .Distinct()
            .ToListAsync(ct);

        if (staff.Count == 0)
            return;

        await notifications.NotifyManyAsync(
            staff,
            NotificationType.Attendance,
            isDenial ? "إنذار حرمان طالب" : "إنذار غياب طالب",
            $"{studentName} في سكشن {sectionNumber}: {message}",
            record.Id,
            nameof(AttendanceRecord),
            ct
        );
    }
}
