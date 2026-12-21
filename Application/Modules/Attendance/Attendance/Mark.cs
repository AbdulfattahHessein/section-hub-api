using Application.Authentication;
using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Application.Database.Extensions;
using Application.Services.Notifications;
using Domain.Common;
using Domain.Modules.Attendance;
using Domain.Modules.Sections;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Attendance;

public sealed class Mark(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settings,
    INotificationDispatcher notifications
) : IResultRequestHandler<Mark.Command, BaseResponse>
{
    public sealed record Command(
        Guid SessionId,
        Guid StudentId,
        AttendanceStatus Status,
        string? ExcusedReason
    ) : IResultRequest<BaseResponse>, IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, SessionId, ct);
    }

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SessionId).NotEmpty();
            RuleFor(x => x.StudentId).NotEmpty();
            RuleFor(x => x.Status).IsInEnum();
            RuleFor(x => x.ExcusedReason).MaximumLength(500);
        }
    }

    public async Task<Result<BaseResponse>> Handle(Command command, CancellationToken ct = default)
    {
        var session = await context.ActualSectionSessions.AccessibleSessionAsync(
            userContext,
            command.SessionId,
            ct
        );
        if (session is null)
            return Domain.Modules.Identity.User.Errors.Forbidden();

        if (!session.AcceptsAttendance)
            return ActualSectionSession.Errors.AttendanceOnCancelled();

        if (session.IsAttendanceClosed)
            return ActualSectionSession.Errors.AttendanceClosed();

        if (
            command.Status == AttendanceStatus.Excused
            && string.IsNullOrWhiteSpace(command.ExcusedReason)
        )
            return new ValidationError("Attendance.ExcusedReasonRequired", "سبب العذر إجباري.");

        if (!await context.Users.AnyAsync(x => x.Id == command.StudentId, ct))
            return Domain.Modules.Identity.User.Errors.NotFound(command.StudentId);

        var enrolled = await context.SectionEnrollments.AnyAsync(
            x => x.SectionId == session.SectionId && x.StudentId == command.StudentId,
            ct
        );

        Guid? homeSectionId = null;
        var isGuest = false;
        if (!enrolled)
        {
            // Guest student: must be enrolled in another section of the same offering.
            homeSectionId = await context
                .SectionEnrollments.Where(x =>
                    x.StudentId == command.StudentId
                    && x.Section.CourseOfferingId == session.Section.CourseOfferingId
                )
                .Select(x => (Guid?)x.SectionId)
                .SingleOrDefaultAsync(ct);

            if (homeSectionId is null)
                return AttendanceRecord.Errors.NoHomeSection();

            isGuest = true;
        }

        // One row per student per course week, whichever section it was taken in.
        // Enforcing it on both sides (and not only when marking a guest) is what keeps a
        // guest attendance from coexisting with a false absence at home, and a week from
        // counting twice in the rate. A cancelled session never happened, so its rows do
        // not occupy the week (a makeup lives in the same week as what it compensates).
        var duplicate = await context.AttendanceRecords.AnyAsync(
            x =>
                x.StudentId == command.StudentId
                && x.ActualSectionSessionId != session.Id
                && x.Session.WeekNumber == session.WeekNumber
                && x.Session.Section.CourseOfferingId == session.Section.CourseOfferingId
                && x.Session.Status != SessionStatus.Cancelled,
            ct
        );
        if (duplicate)
            return AttendanceRecord.Errors.DuplicateWeekAttendance();

        var record = await context.AttendanceRecords.SingleOrDefaultAsync(
            x => x.ActualSectionSessionId == session.Id && x.StudentId == command.StudentId,
            ct
        );

        // Both are read before the mark is applied: the notification rules compare what the
        // student's record said before this save with what it says after it.
        var isNewRecord = record is null;
        var wasAbsent = record?.Status == AttendanceStatus.Absent;

        if (record is null)
        {
            record = new AttendanceRecord
            {
                ActualSectionSessionId = session.Id,
                StudentId = command.StudentId,
                IsGuest = isGuest,
                HomeSectionId = homeSectionId,
            };
            context.AttendanceRecords.Add(record);
        }

        record.Status = command.Status;
        record.ExcusedReason = string.IsNullOrWhiteSpace(command.ExcusedReason)
            ? null
            : command.ExcusedReason.Trim();

        if (isNewRecord && isGuest)
            await AttendanceNotifications.GuestAttendanceRecordedAsync(
                context,
                notifications,
                session,
                record,
                userContext.UserId,
                ct
            );
        else if (!isGuest)
            await AttendanceNotifications.WarnIfAbsenceCrossedAsync(
                context,
                notifications,
                await settings.GetAsync(ct),
                session,
                record,
                wasAbsent,
                isNewRecord,
                ct
            );

        await context.SaveChangesAsync(ct);

        return new BaseResponse(record.Id);
    }
}
