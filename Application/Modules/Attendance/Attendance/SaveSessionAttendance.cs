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

/// <summary>
/// The whole sheet in one request: a TA marks the exceptions during the session and saves once,
/// instead of one round trip per student. Unchanged rows are skipped, so saving twice is quiet.
/// </summary>
/// <remarks>
/// Guests keep the single-mark endpoint: they need the home-section and duplicate-week rules,
/// and there is at most one or two of them per session.
/// </remarks>
public sealed class SaveSessionAttendance(
    IAppDbContext context,
    IUserContext userContext,
    AttendanceSettingsStore settings,
    INotificationDispatcher notifications
) : IResultRequestHandler<SaveSessionAttendance.Command, SaveSessionAttendance.Response>
{
    public sealed record MarkItem(Guid StudentId, AttendanceStatus Status, string? ExcusedReason);

    public sealed record Command(Guid SessionId, List<MarkItem> Marks)
        : IResultRequest<Response>,
            IGuardArchivedYear
    {
        public Task<Guid?> ResolveAcademicYearIdAsync(IAppDbContext db, CancellationToken ct) =>
            AcademicYearResolver.FromSessionAsync(db, SessionId, ct);
    }

    public sealed record Response(int Saved);

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.SessionId).NotEmpty();
            RuleFor(x => x.Marks)
                .NotEmpty()
                .Must(marks =>
                    marks.Select(mark => mark.StudentId).Distinct().Count() == marks.Count
                )
                .WithMessage("لا يمكن إرسال أكثر من صف واحد لنفس الطالب.");
            RuleForEach(x => x.Marks)
                .ChildRules(mark =>
                {
                    mark.RuleFor(x => x.StudentId).NotEmpty();
                    mark.RuleFor(x => x.Status).IsInEnum();
                    mark.RuleFor(x => x.ExcusedReason).MaximumLength(500);
                    mark.RuleFor(x => x)
                        .Must(x =>
                            x.Status != AttendanceStatus.Excused
                            || !string.IsNullOrWhiteSpace(x.ExcusedReason)
                        )
                        .WithMessage("سبب العذر إجباري.");
                });
        }
    }

    public async Task<Result<Response>> Handle(Command command, CancellationToken ct = default)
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

        var studentIds = command.Marks.Select(mark => mark.StudentId).ToList();
        var enrolled = await context
            .SectionEnrollments.Where(x =>
                x.SectionId == session.SectionId && studentIds.Contains(x.StudentId)
            )
            .Select(x => x.StudentId)
            .ToListAsync(ct);

        var records = await context
            .AttendanceRecords.Where(x =>
                x.ActualSectionSessionId == session.Id && studentIds.Contains(x.StudentId)
            )
            .ToDictionaryAsync(x => x.StudentId, ct);

        // One stale row rejects the sheet: half a roster saved silently is worse than a retry.
        // A guest already on the sheet may be re-marked; a new guest still goes through Mark,
        // which owns the home-section and duplicate-week rules.
        if (
            command.Marks.Any(mark =>
                !enrolled.Contains(mark.StudentId) && !records.ContainsKey(mark.StudentId)
            )
        )
            return AttendanceRecord.Errors.StaleRoster();

        // Same one-row-per-week rule as the single mark, checked for the whole sheet in one
        // query. A row that already has a record in another live session of this course week
        // (their own section, or as a guest) would double the week, so the sheet is rejected
        // whole rather than saved half-right.
        var markedElsewhere = await context.AttendanceRecords.AnyAsync(
            x =>
                studentIds.Contains(x.StudentId)
                && x.ActualSectionSessionId != session.Id
                && x.Session.WeekNumber == session.WeekNumber
                && x.Session.Section.CourseOfferingId == session.Section.CourseOfferingId
                && x.Session.Status != SessionStatus.Cancelled,
            ct
        );
        if (markedElsewhere)
            return AttendanceRecord.Errors.DuplicateWeekAttendance();

        var saved = 0;
        // Read once for the whole sheet: the thresholds cannot change mid-save.
        var attendanceSettings = await settings.GetAsync(ct);

        foreach (var mark in command.Marks)
        {
            var reason = string.IsNullOrWhiteSpace(mark.ExcusedReason)
                ? null
                : mark.ExcusedReason.Trim();

            records.TryGetValue(mark.StudentId, out var record);
            var isNewRecord = record is null;
            var wasAbsent = record?.Status == AttendanceStatus.Absent;

            // Saving an unchanged row must not touch UpdatedAt or re-run the warning rules.
            if (record is not null && record.Status == mark.Status && record.ExcusedReason == reason)
                continue;

            if (record is null)
            {
                record = new AttendanceRecord
                {
                    ActualSectionSessionId = session.Id,
                    StudentId = mark.StudentId,
                    IsGuest = false,
                };
                context.AttendanceRecords.Add(record);
                records[mark.StudentId] = record;
            }

            record.Status = mark.Status;
            record.ExcusedReason = reason;

            // A QR row the TA overrules is no longer the student's own word: the standing
            // decision is a human's. CheckedInAt stays — it still says the student scanned.
            if (
                record.Source == AttendanceSource.Qr
                && mark.Status != AttendanceStatus.Present
                && mark.Status != AttendanceStatus.Late
            )
                record.Source = AttendanceSource.Manual;

            saved++;

            // Guest rows are not part of the student's own rate, so they cannot cross a line.
            if (!record.IsGuest)
                await AttendanceNotifications.WarnIfAbsenceCrossedAsync(
                    context,
                    notifications,
                    attendanceSettings,
                    session,
                    record,
                    wasAbsent,
                    isNewRecord,
                    ct
                );
        }

        await context.SaveChangesAsync(ct);

        return new Response(saved);
    }
}
