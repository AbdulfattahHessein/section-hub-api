using System.Globalization;
using Application.Database;
using Application.Services.Notifications;
using Domain.Modules.Notifications;
using Domain.Modules.Sections;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Sections.Sessions;

/// <summary>
/// The words a section's students read when one of its sessions moves, is cancelled, is
/// scheduled as a makeup, or is handed to a substitute TA — and who reads them: the students
/// enrolled in that section, read from Sections' own tables so no other module has a say in
/// the audience.
/// </summary>
/// <remarks>
/// Every call happens inside the handler's unit of work and before its <c>SaveChangesAsync</c>,
/// so the intent is committed together with the change it describes and the outbox delivers it
/// afterwards (SRS §14: an urgent change, a makeup, a substitute or a bonus reaches the
/// concerned party, not a screen they may never open).
/// </remarks>
internal static class SessionNotifications
{
    /// <summary>
    /// A session was rescheduled, moved to another venue, or cancelled. Call it after the
    /// changes are applied to <paramref name="session"/>, so the message reads the new values.
    /// </summary>
    public static Task SessionChangedAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        ActualSectionSession session,
        string sectionNumber,
        string venueName,
        CancellationToken ct
    ) =>
        session.Status == SessionStatus.Cancelled
            ? SendToStudentsAsync(
                context,
                notifications,
                session,
                "إلغاء جلسة",
                $"تم إلغاء جلسة سكشن {sectionNumber} يوم {Date(session)}.{Reason(session.ChangeReason)}",
                ct
            )
            : SendToStudentsAsync(
                context,
                notifications,
                session,
                "تغيير في موعد جلسة",
                $"تغيّر موعد جلسة سكشن {sectionNumber} إلى {Date(session)} من"
                    + $" {Time(session.StartTime)} إلى {Time(session.EndTime)} في {venueName}."
                    + Reason(session.ChangeReason),
                ct
            );

    /// <summary>
    /// A makeup session was scheduled for the section. When it compensates a specific meeting,
    /// the message says which one — a date alone leaves the student guessing which week moved.
    /// </summary>
    public static Task MakeupScheduledAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        ActualSectionSession session,
        string sectionNumber,
        string venueName,
        int? compensatedWeek,
        CancellationToken ct
    ) =>
        SendToStudentsAsync(
            context,
            notifications,
            session,
            "جلسة تعويضية جديدة",
            $"تم تحديد جلسة تعويضية لسكشن {sectionNumber} يوم {Date(session)} من"
                + $" {Time(session.StartTime)} إلى {Time(session.EndTime)} في {venueName}."
                + (
                    compensatedWeek is null
                        ? string.Empty
                        : $" (تعويضًا عن جلسة الأسبوع {compensatedWeek})"
                )
                + Reason(session.ChangeReason),
            ct
        );

    /// <summary>
    /// A substitute TA took over a session. The students need to know who is in front of them,
    /// and the substitute needs the assignment in writing.
    /// </summary>
    public static async Task SubstituteAssignedAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        ActualSectionSession session,
        string sectionNumber,
        Guid substituteUserId,
        string substituteName,
        string reason,
        CancellationToken ct
    )
    {
        await SendToStudentsAsync(
            context,
            notifications,
            session,
            "معيد بديل",
            $"سيتولى {substituteName} جلسة سكشن {sectionNumber} يوم {Date(session)} من"
                + $" {Time(session.StartTime)} إلى {Time(session.EndTime)}. السبب: {reason}",
            ct
        );

        await notifications.NotifyAsync(
            substituteUserId,
            NotificationType.Session,
            "تغطية جلسة",
            $"أُسندت إليك تغطية جلسة سكشن {sectionNumber} يوم {Date(session)} من"
                + $" {Time(session.StartTime)} إلى {Time(session.EndTime)}.",
            session.Id,
            nameof(ActualSectionSession),
            ct
        );
    }

    /// <summary>
    /// Queues one message for the section's students. Recipients are read here rather than
    /// passed in, so a caller cannot accidentally announce a session to the wrong class.
    /// </summary>
    private static async Task SendToStudentsAsync(
        IAppDbContext context,
        INotificationDispatcher notifications,
        ActualSectionSession session,
        string title,
        string message,
        CancellationToken ct
    )
    {
        var students = await context
            .SectionEnrollments.Where(enrolment => enrolment.SectionId == session.SectionId)
            .Select(enrolment => enrolment.StudentId)
            .Distinct()
            .ToListAsync(ct);

        await notifications.NotifyManyAsync(
            students,
            NotificationType.Session,
            title,
            message,
            session.Id,
            nameof(ActualSectionSession),
            ct
        );
    }

    /// <summary>
    /// The section's number, read here because every message names the section and none of the
    /// callers otherwise carries it.
    /// </summary>
    public static Task<string> SectionNumberAsync(
        IAppDbContext context,
        Guid sectionId,
        CancellationToken ct
    ) =>
        context.Sections.Where(x => x.Id == sectionId).Select(x => x.SectionNumber).SingleAsync(ct);

    private static string Date(ActualSectionSession session) =>
        session.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Time(TimeOnly time) =>
        time.ToString("HH\\:mm", CultureInfo.InvariantCulture);

    private static string Reason(string? reason) =>
        string.IsNullOrWhiteSpace(reason) ? string.Empty : $" السبب: {reason}";
}
