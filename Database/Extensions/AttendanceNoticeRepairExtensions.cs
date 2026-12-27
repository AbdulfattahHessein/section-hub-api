using Application.Common.Academic;
using Application.Common.Attendance;
using Application.Database;
using Application.Modules.Attendance.Attendance;
using Domain.Modules.Attendance;
using Domain.Modules.Notifications;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Database.Extensions;

/// <summary>
/// A one-time repair of the attendance notices written before the absence rate moved onto the
/// term's teaching weeks. It runs at startup like a migration, and it is idempotent by what it
/// looks for: a rewritten row no longer mentions جلسة, so a second run finds nothing.
/// </summary>
public static class AttendanceNoticeRepairExtensions
{
    /// <summary>The word every notice written by the old rule carries, and the new ones never do.</summary>
    private const string OldDenominatorMarker = "جلسة";

    public static async Task ApplyAttendanceNoticeRepairAsync(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateAsyncScope();

        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<IAppDbContext>>();

        try
        {
            var thresholds = await scope
                .ServiceProvider.GetRequiredService<AttendanceSettingsStore>()
                .GetAsync();

            var stale = await db
                .Notifications.Where(n =>
                    n.Type == NotificationType.Attendance
                    && n.RelatedEntityType == nameof(AttendanceRecord)
                    && n.RelatedEntityId != null
                    && n.Message.Contains(OldDenominatorMarker)
                )
                .ToListAsync();

            var rewritten = 0;
            var withdrawn = 0;

            foreach (var notice in stale)
            {
                var row = await db
                    .AttendanceRecords.AsNoTracking()
                    .Where(r => r.Id == notice.RelatedEntityId!.Value)
                    .Select(r => new
                    {
                        r.StudentId,
                        r.Session.Date,
                        r.Session.SectionId,
                        r.Session.Section.SectionNumber,
                        r.Session.Section.CourseOfferingId,
                    })
                    .FirstOrDefaultAsync();

                // The record behind the notice is gone: nothing honest can be recomputed from it,
                // so it is left as it is and named in the log rather than guessed at.
                if (row is null)
                {
                    logger.LogWarning(
                        "Attendance notice {NoticeId} has no record behind it; left unchanged.",
                        notice.Id
                    );
                    continue;
                }

                var studentName = await db
                    .Users.Where(u => u.Id == row.StudentId)
                    .Select(u => u.Name)
                    .FirstOrDefaultAsync();

                if (string.IsNullOrWhiteSpace(studentName))
                {
                    logger.LogWarning(
                        "Attendance notice {NoticeId} names a student that no longer exists; left unchanged.",
                        notice.Id
                    );
                    continue;
                }

                var teachingWeeks = await db.ForSectionsAsync([row.SectionId]);

                // Absences as they stood when the notice was written: the same offering, sessions
                // dated on or before this one. The count is the student's record, not a guess.
                var absent = await db
                    .AttendanceRecords.Countable()
                    .CountAsync(r =>
                        r.StudentId == row.StudentId
                        && r.Session.Section.CourseOfferingId == row.CourseOfferingId
                        && r.Session.Date <= row.Date
                        && r.Status == AttendanceStatus.Absent
                    );

                var old = new OldNotice(
                    studentName,
                    row.SectionNumber,
                    absent,
                    teachingWeeks,
                    // The staff copies were titled "… طالب"; the student's copy never says that.
                    WasStaffCopy: notice.Title.Contains("طالب"),
                    ClaimedDenial: notice.Title.Contains("حرمان")
                );

                var result = AttendanceNoticeRewrite.Rewrite(old, thresholds.DenialAbsencePercent);
                notice.Rewrite(result.Title, result.Message);

                rewritten++;
                if (result.ClaimWithdrawn) withdrawn++;
            }

            if (rewritten > 0) await db.SaveChangesAsync();

            if (stale.Count > 0)
                logger.LogInformation(
                    "Attendance notices repaired: {Rewritten} of {Found} rewritten, {Withdrawn} denial claims withdrawn.",
                    rewritten,
                    stale.Count,
                    withdrawn
                );
        }
        catch (Exception ex)
        {
            // A failed repair must not stop the site from starting; the notices stay as they are.
            logger.LogError(ex, "Attendance notice repair failed.");
        }
    }
}
