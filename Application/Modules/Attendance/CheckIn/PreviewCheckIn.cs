using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.CheckIn;

/// <summary>
/// What a student's phone shows after scanning: which session this is, whether the window is
/// still open, and whether they have anything left to do. Read-only, so a preview never marks.
/// </summary>
public sealed class PreviewCheckIn(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settings
)
    : IResultRequestHandler<PreviewCheckIn.Query, PreviewCheckIn.Response>
{
    public sealed record Query(string Token) : IResultRequest<Response>;

    /// <summary>
    /// Why a student cannot check in, as a code the client translates — the sentence a student
    /// reads belongs to the UI language, not to this handler.
    /// </summary>
    public static class BlockedReasons
    {
        public const string Expired = "expired";
        public const string Closed = "closed";
        public const string NotStarted = "notStarted";
        public const string NotEnrolled = "notEnrolled";
        public const string AlreadyMarked = "alreadyMarked";
    }

    public sealed record Response
    {
        /// <summary>The section itself, so the page can offer the student their own section view.</summary>
        public required Guid SectionId { get; init; }
        public required string CourseCode { get; init; }
        public required string CourseTitle { get; init; }
        public required string SectionNumber { get; init; }
        public int WeekNumber { get; init; }
        public DateOnly Date { get; init; }
        public TimeOnly StartTime { get; init; }
        public TimeOnly EndTime { get; init; }
        public string? VenueName { get; init; }
        public string? TaName { get; init; }
        public bool IsOpen { get; init; }
        public DateTimeOffset? ExpiresAt { get; init; }
        public AttendanceStatus? MyStatus { get; init; }
        public bool CanCheckIn { get; init; }
        public string? BlockedReason { get; init; }
    }

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        // The scanned segment is the window's public id plus a code for one 30-second step.
        if (!CheckInToken.TrySplit(query.Token, out var publicId, out var rotating))
            return AttendanceCheckInCode.Errors.NotFound();

        var code = await context.AttendanceCheckInCodes
            .AsNoTracking()
            .Where(x => x.PublicId == publicId)
            .Select(x => new
            {
                x.Token,
                x.PublicId,
                x.OpensAt,
                x.ExpiresAt,
                x.RevokedAt,
                x.PausedAt,
                SessionId = x.Session.Id,
                x.Session.SectionId,
                x.Session.WeekNumber,
                x.Session.Date,
                x.Session.StartTime,
                x.Session.EndTime,
                x.Session.Status,
                x.Session.AttendanceClosedAt,
                CourseCode = x.Session.Section.CourseOffering.Course.Code,
                CourseTitle = x.Session.Section.CourseOffering.Course.Title,
                SectionNumber = x.Session.Section.SectionNumber,
                VenueName = x.Session.Venue.Name,
                TaName = x.Session.EffectiveTA.Name,
            })
            .SingleOrDefaultAsync(ct);

        if (code is null)
            return AttendanceCheckInCode.Errors.NotFound();

        var now = DateTimeOffset.UtcNow;

        // An old step is exactly what a forwarded screenshot looks like: the page says the
        // code expired, and asks for a fresh scan rather than a retry.
        //
        // A paused window is the exception: the TA stopped the rotation on purpose, so the code
        // on the projector is the one derived at the instant of the pause. Comparing it against
        // the clock would expire the very QR the room is looking at, and the student would be
        // told to ask for a code that is already on screen. SubmitCheckIn already honours this.
        var rotateSeconds = (await settings.GetAsync(ct)).CheckInRotateSeconds;
        var comparedAt = code.PausedAt ?? now;
        if (!CheckInToken.Matches(code.Token, code.PublicId, rotating, comparedAt, rotateSeconds))
            return AttendanceCheckInCode.Errors.Expired();

        var me = userContext.UserId;

        var enrolled = await context.SectionEnrollments.AnyAsync(
            x => x.SectionId == code.SectionId && x.StudentId == me,
            ct
        );

        var record = await context.AttendanceRecords
            .AsNoTracking()
            .Where(x => x.ActualSectionSessionId == code.SessionId && x.StudentId == me)
            .Select(x => new { x.Status })
            .SingleOrDefaultAsync(ct);

        var sessionClosed =
            code.Status == SessionStatus.Cancelled || code.AttendanceClosedAt is not null;
        var windowOpen =
            code.RevokedAt is null && now >= code.OpensAt && now < code.ExpiresAt;
        // The scan is only worth offering once the session has actually begun: the page says so
        // before the student taps, instead of taking the tap and refusing it afterwards.
        var started = now >= FacultyClock.At(code.Date, code.StartTime);

        string? blocked = null;
        if (!enrolled)
            blocked = BlockedReasons.NotEnrolled;
        else if (sessionClosed)
            blocked = BlockedReasons.Closed;
        else if (!started)
            blocked = BlockedReasons.NotStarted;
        else if (!windowOpen)
            blocked = BlockedReasons.Expired;
        else if (record is not null)
            blocked = BlockedReasons.AlreadyMarked;

        return new Response
        {
            SectionId = code.SectionId,
            CourseCode = code.CourseCode,
            CourseTitle = code.CourseTitle,
            SectionNumber = code.SectionNumber,
            WeekNumber = code.WeekNumber,
            Date = code.Date,
            StartTime = code.StartTime,
            EndTime = code.EndTime,
            VenueName = code.VenueName,
            TaName = code.TaName,
            IsOpen = windowOpen && !sessionClosed && started,
            ExpiresAt = code.ExpiresAt,
            MyStatus = record?.Status,
            CanCheckIn = blocked is null,
            BlockedReason = blocked,
        };
    }
}
