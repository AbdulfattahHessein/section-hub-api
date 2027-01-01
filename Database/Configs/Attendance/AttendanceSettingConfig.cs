using Domain.Modules.Attendance;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Attendance;

internal sealed class AttendanceSettingConfig : IEntityTypeConfiguration<AttendanceSetting>
{
    public void Configure(EntityTypeBuilder<AttendanceSetting> builder)
    {
        builder.ToTable("AttendanceSettings");

        builder.Property(x => x.WarningAbsencePercent).IsRequired();
        builder.Property(x => x.DenialAbsencePercent).IsRequired();
        builder.Property(x => x.RiskAttendancePercent).IsRequired();
        builder.Property(x => x.CheckInWindowMinutes).IsRequired().HasDefaultValue(20);
        builder.Property(x => x.CheckInRotateSeconds).IsRequired().HasDefaultValue(30);
        builder
            .Property(x => x.CheckInLateGraceMinutes)
            .IsRequired()
            .HasDefaultValue(AttendanceSetting.DefaultCheckInLateGraceMinutes);
        builder.Property(x => x.EmailNotificationsEnabled).IsRequired().HasDefaultValue(true);
    }
}
