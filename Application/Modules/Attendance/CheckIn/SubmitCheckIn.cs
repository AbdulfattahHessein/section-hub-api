using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// A student confirms their own attendance. The row it writes is an ordinary
/// <see cref="AttendanceRecord"/>, so it lands in the same sheet, the same rates and the same
/// sign-off as a row the TA typed — the only difference is <see cref="AttendanceRecord.Source"/>.
/// </summary>
/// <remarks>
/// The status is the clock's answer, not the student's: a scan inside the session's grace window
/// records <c>Present</c>, anything later records <c>Late</c>. The line is policy, so an
/// administrator moves it in settings without a deployment, and a TA can still flip any single
/// row in the sheet. A student is never offered a status they could choose wrongly.
/// </remarks>
public sealed class SubmitCheckIn(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settings
)
    : IResultRequestHandler<SubmitCheckIn.Command, SubmitCheckIn.Response>
{
    public sealed record Command(string Token, string? Ip = null) : IResultRequest<Response>, IGuardArchivedYear
    {
        public async Task<Guid?> ResolveAcademicYearIdAsync(
            IAppDbContext db,
            CancellationToken ct
        )
        {
            if (!CheckInToken.TrySplit(Token, out var publicId, out _))
                return null;

            var sessionId = await db.AttendanceCheckInCodes
                .Where(x => x.PublicId == publicId)
                .Select(x => (Guid?)x.ActualSectionSessionId)
                .SingleOrDefaultAsync(ct);

            return sessionId is { } id
                ? await AcademicYearResolver.FromSessionAsync(db, id, ct)
                : null;
        }
    }

    public sealed record Response
    {
        public required AttendanceStatus Status { get; init; }
        public required DateTimeOffset CheckedInAt { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required string SectionNumber { get; init; }
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Token).NotEmpty().MaximumLength(64);
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
    {
        if (!CheckInToken.TrySplit(command.Token, out var publicId, out var rotating))
            return AttendanceCheckInCode.Errors.NotFound();

        var code = await context.AttendanceCheckInCodes
            .Include(x => x.Session)
                .ThenInclude(x => x.Section)
                    .ThenInclude(x => x.CourseOffering)
                        .ThenInclude(x => x.Course)
            .SingleOrDefaultAsync(x => x.PublicId == publicId, ct);

        if (code is null)
            return AttendanceCheckInCode.Errors.NotFound();

        var now = DateTimeOffset.UtcNow;

        // Only this step or the one before it: a code carried over from an earlier minute is
        // a forwarded screenshot, not a student at the door.
        var policy = await settings.GetAsync(ct);
        // A paused window keeps the code it had when the TA stopped the rotation.
        var comparedAt = code.PausedAt ?? now;
        if (
            !CheckInToken.Matches(
                code.Token,
                code.PublicId,
                rotating,
                comparedAt,
                policy.CheckInRotateSeconds
            )
        )
            return AttendanceCheckInCode.Errors.Expired();

        if (code.IsRevoked)
            return AttendanceCheckInCode.Errors.Revoked();
        if (now < code.OpensAt || now >= code.ExpiresAt)
            return AttendanceCheckInCode.Errors.Expired();

        var session = code.Session;
        if (!session.AcceptsAttendance)
            return ActualSectionSession.Errors.AttendanceOnCancelled();
        if (session.IsAttendanceClosed)
            return ActualSectionSession.Errors.AttendanceClosed();

        // The window closes at the end; it has no beginning. A TA who opens the code early, or
        // opens a session dated next week to show the screen, would otherwise collect «حاضر»
        // for a class that has not met yet. Refused here, before anything is written.
        var startsAt = FacultyClock.At(session.Date, session.StartTime);
        if (now < startsAt)
            return AttendanceCheckInCode.Errors.NotStarted();

        var me = userContext.UserId;

        var enrolled = await context.SectionEnrollments.AnyAsync(
            x => x.SectionId == session.SectionId && x.StudentId == me,
            ct
        );
        if (!enrolled)
            return AttendanceCheckInCode.Errors.NotEnrolled();

        var record = await context.AttendanceRecords.SingleOrDefaultAsync(
            x => x.ActualSectionSessionId == session.Id && x.StudentId == me,
            ct
        );

        // Scanning twice is what a flaky signal looks like, not a mistake: answer the same way.
        if (
            record is not null
            && (record.Status == AttendanceStatus.Present || record.Status == AttendanceStatus.Late)
        )
        {
            // The row may already be present because the TA marked it. The student has now
            // confirmed too, and the TA's panel counts confirmations - so record the
            // confirmation without touching the mark the TA chose.
            // Written with a targeted update on purpose: the row's audit stamp is the TA's, and
            // a student confirming must not look like the person who set the mark. The scan
            // only adds its own facts - when the phone confirmed, and from where.
            var ip = string.IsNullOrWhiteSpace(command.Ip) ? null : command.Ip.Trim();
            await context
                .AttendanceRecords.Where(x => x.Id == record.Id)
                .ExecuteUpdateAsync(
                    setters =>
                        setters
                            .SetProperty(x => x.CheckedInAt, x => x.CheckedInAt ?? now)
                            .SetProperty(x => x.Source, AttendanceSource.Qr)
                            .SetProperty(
                                x => x.CheckInIp,
                                x => x.CheckInIp == null || x.CheckInIp == "" ? ip : x.CheckInIp
                            ),
                    ct
                );

            // Re-read the row so the answer carries what actually landed.
            var saved = await context
                .AttendanceRecords.AsNoTracking()
                .SingleAsync(x => x.Id == record.Id, ct);
            record = saved;

            return new Response
            {
                Status = record.Status,
                CheckedInAt = record.CheckedInAt ?? record.CreatedAt,
                CourseCode = session.Section.CourseOffering.Course.Code,
            CourseTitle = session.Section.CourseOffering.Course.Title,
                SectionNumber = session.Section.SectionNumber,
            };
        }

        // A TA already decided this row (an absence, an excuse). Their mark stands; the student
        // takes it up with them rather than overwriting the sheet from a phone.
        if (record is not null)
            return AttendanceCheckInCode.Errors.AlreadyMarked();

        // One countable row per student per course week, including a week they sat elsewhere.
        var markedElsewhere = await context.AttendanceRecords.AnyAsync(
            x =>
                x.StudentId == me
                && x.ActualSectionSessionId != session.Id
                && x.Session.WeekNumber == session.WeekNumber
                && x.Session.Section.CourseOfferingId == session.Section.CourseOfferingId
                && x.Session.Status != SessionStatus.Cancelled,
            ct
        );
        if (markedElsewhere)
            return AttendanceRecord.Errors.DuplicateWeekAttendance();

        // On time or late is measured from the session's own start, not from when the window was
        // opened: a TA who opens the code twenty minutes late does not turn the room into late
        // arrivals, and a student who scans at minute sixteen does not get away with "present".
        var lateAfter = startsAt.AddMinutes(policy.CheckInLateGraceMinutes);
        var status = now <= lateAfter ? AttendanceStatus.Present : AttendanceStatus.Late;

        record = new AttendanceRecord
        {
            ActualSectionSessionId = session.Id,
            StudentId = me,
            Status = status,
            IsGuest = false,
            Source = AttendanceSource.Qr,
            CheckedInAt = now,
            CheckInIp = string.IsNullOrWhiteSpace(command.Ip) ? null : command.Ip.Trim(),
        };
        context.AttendanceRecords.Add(record);
        await context.SaveChangesAsync(ct);

        return new Response
        {
            Status = record.Status,
            CheckedInAt = now,
            CourseCode = session.Section.CourseOffering.Course.Code,
            CourseTitle = session.Section.CourseOffering.Course.Title,
            SectionNumber = session.Section.SectionNumber,
        };
    }
}
