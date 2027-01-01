using Application.Common.Attendance;
using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Settings;

/// <summary>The thresholds the absence warnings use, as the settings screen shows them.</summary>
public sealed class GetSettings(IAppDbContext context, AttendanceSettingsStore store)
    : IResultRequestHandler<GetSettings.Query, GetSettings.Response>
{
    public sealed record Query : IResultRequest<Response>;

    public sealed record Response(
        int WarningAbsencePercent,
        int DenialAbsencePercent,
        int RiskAttendancePercent,
        int CheckInWindowMinutes,
        int CheckInRotateSeconds,
        int CheckInLateGraceMinutes,
        bool EmailNotificationsEnabled
    );

    public async Task<Result<Response>> Handle(Query query, CancellationToken ct = default)
    {
        var settings = await store.GetAsync(ct);

        return new Response(
            settings.WarningAbsencePercent,
            settings.DenialAbsencePercent,
            settings.RiskAttendancePercent,
            settings.CheckInWindowMinutes,
            settings.CheckInRotateSeconds,
            settings.CheckInLateGraceMinutes,
            settings.EmailNotificationsEnabled
        );
    }
    }
