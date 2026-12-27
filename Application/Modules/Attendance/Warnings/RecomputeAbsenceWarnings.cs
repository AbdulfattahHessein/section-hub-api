using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Warnings;

/// <summary>
/// The absence-warning pass: recomputes every student's rate from the records and sends one
/// message per student per level, listing the courses that crossed.
/// </summary>
/// <remarks>
/// The per-course notices this replaced said the same sentence six times for a student in six
/// sections. The digest keeps the count honest and the feed readable, and the idempotency moved
/// with it: a message is keyed by its reader and its level, measured against the term it belongs
/// to, so a repeat run over unchanged attendance finds it and sends nothing.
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

        var students = await context
            .SectionEnrollments.AsNoTracking()
            .Where(e =>
                command.CourseOfferingId == null
                || e.Section.CourseOfferingId == command.CourseOfferingId
            )
            .Select(e => e.StudentId)
            .Distinct()
            .ToListAsync(ct);

        if (students.Count == 0)
            return new Response(0, 0, 0, 0);

        var overWarning = 0;
        var overDenial = 0;
        var sent = 0;
        var alreadyWarned = 0;

        foreach (var studentId in students)
        {
            var digest = await AbsenceWarningDigest.SendForStudentAsync(
                context,
                notifications,
                attendanceSettings,
                studentId,
                ct: ct
            );

            if (digest.OverWarning)
                overWarning++;
            if (digest.OverDenial)
                overDenial++;

            sent += digest.Sent;
            alreadyWarned += digest.AlreadyWarned;
        }

        // The dispatcher queues into the outbox and commits with the caller's SaveChanges —
        // without this line the pass reports what it sent and nothing is ever written.
        await context.SaveChangesAsync(ct);

        return new Response(overWarning, overDenial, sent, alreadyWarned);
    }
}
