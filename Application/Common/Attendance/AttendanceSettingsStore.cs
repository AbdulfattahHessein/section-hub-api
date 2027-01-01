using Application.Database;
using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;

namespace Application.Common.Attendance;

/// <summary>
/// Reads the absence thresholds from their stored row (falling back to the
/// defaults) so an administrator's change applies to the next request without a
/// restart. One row on the primary key - no cache to invalidate.
/// </summary>
public sealed class AttendanceSettingsStore(IAppDbContext context, AttendanceSettings defaults)
{
    public async Task<AttendanceSettings> GetAsync(CancellationToken ct = default)
    {
        var row = await context
            .AttendanceSettings.AsNoTracking()
            .Select(x => new AttendanceSettings
            {
                WarningAbsencePercent = x.WarningAbsencePercent,
                DenialAbsencePercent = x.DenialAbsencePercent,
                RiskAttendancePercent = x.RiskAttendancePercent,
                CheckInWindowMinutes = x.CheckInWindowMinutes,
                CheckInRotateSeconds = x.CheckInRotateSeconds,
                CheckInLateGraceMinutes = x.CheckInLateGraceMinutes,
                EmailNotificationsEnabled = x.EmailNotificationsEnabled,
            })
            .FirstOrDefaultAsync(ct);

        return row ?? defaults;
    }
}
