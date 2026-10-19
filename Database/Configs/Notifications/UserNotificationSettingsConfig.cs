using Domain.Modules.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Database.Configs.Notifications;

internal sealed class UserNotificationSettingsConfig
    : IEntityTypeConfiguration<UserNotificationSettings>
{
    public void Configure(EntityTypeBuilder<UserNotificationSettings> builder)
    {
        builder.ToTable("UserNotificationSettings");

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.NotifySession).IsRequired();
        builder.Property(x => x.NotifyAttendance).IsRequired();
        builder.Property(x => x.NotifyCurriculum).IsRequired();
        builder.Property(x => x.NotifyGrades).IsRequired();
        builder.Property(x => x.SendInSystem).IsRequired();
        builder.Property(x => x.SendViaEmail).IsRequired();
        builder.Property(x => x.SendViaSms).IsRequired();

        // One row per recipient. Rows are sparse: a user with no row accepts the defaults,
        // so nothing has to create one at user-creation time.
        builder.HasIndex(x => x.UserId).IsUnique();
    }
}
