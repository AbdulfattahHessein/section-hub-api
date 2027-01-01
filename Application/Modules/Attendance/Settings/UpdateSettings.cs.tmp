using Application.Common.CQRS;
using Application.Database;
using Domain.Common;
using Domain.Modules.Attendance;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Application.Modules.Attendance.Settings;

/// <summary>An administrator tunes the warning, denial and risk lines.</summary>
public sealed class UpdateSettings(IAppDbContext context)
    : IResultRequestHandler<UpdateSettings.Command>
{
    public sealed record Command(
        int WarningAbsencePercent,
        int DenialAbsencePercent,
        int RiskAttendancePercent,
        int CheckInWindowMinutes = 20,
        int CheckInRotateSeconds = AttendanceSetting.DefaultCheckInRotateSeconds,
        int CheckInLateGraceMinutes = AttendanceSetting.DefaultCheckInLateGraceMinutes,
        bool EmailNotificationsEnabled = true
    ) : IResultRequest;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.WarningAbsencePercent).InclusiveBetween(1, 100);
            RuleFor(x => x.DenialAbsencePercent).InclusiveBetween(1, 100);
            RuleFor(x => x.RiskAttendancePercent).InclusiveBetween(1, 100);
            RuleFor(x => x.CheckInWindowMinutes).InclusiveBetween(1, 180);
            RuleFor(x => x.CheckInRotateSeconds)
                .InclusiveBetween(
                    AttendanceSetting.MinCheckInRotateSeconds,
                    AttendanceSetting.MaxCheckInRotateSeconds
                )
                .WithMessage(
                    $"مدة تغيير الكود يجب أن تكون بين {AttendanceSetting.MinCheckInRotateSeconds} و {AttendanceSetting.MaxCheckInRotateSeconds} ثانية."
                );
            RuleFor(x => x.CheckInLateGraceMinutes)
                .InclusiveBetween(
                    AttendanceSetting.MinCheckInLateGraceMinutes,
                    AttendanceSetting.MaxCheckInLateGraceMinutes
                )
                .WithMessage(
                    $"حد التأخير يجب أن يكون بين {AttendanceSetting.MinCheckInLateGraceMinutes} و {AttendanceSetting.MaxCheckInLateGraceMinutes} دقيقة."
                );
            RuleFor(x => x.DenialAbsencePercent)
                .GreaterThan(x => x.WarningAbsencePercent)
                .WithMessage("حد الحرمان يجب أن يكون أكبر من حد الإنذار.");
        }
    }

    public async Task<Result> Handle(Command command, CancellationToken ct = default)
    {
        // One row; the first save creates it.
        var row = await context.AttendanceSettings.FirstOrDefaultAsync(ct);
        if (row is null)
        {
            row = new AttendanceSetting();
            context.AttendanceSettings.Add(row);
        }

        row.WarningAbsencePercent = command.WarningAbsencePercent;
        row.DenialAbsencePercent = command.DenialAbsencePercent;
        row.RiskAttendancePercent = command.RiskAttendancePercent;
        row.CheckInWindowMinutes = command.CheckInWindowMinutes;
        row.CheckInRotateSeconds = command.CheckInRotateSeconds;
        row.CheckInLateGraceMinutes = command.CheckInLateGraceMinutes;
        row.EmailNotificationsEnabled = command.EmailNotificationsEnabled;

        await context.SaveChangesAsync(ct);

        return Result.Success();
    }
    }
