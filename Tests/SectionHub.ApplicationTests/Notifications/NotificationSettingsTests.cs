using Domain.Modules.Notifications;
using Xunit;

namespace SectionHub.ApplicationTests.Notifications;

/// <summary>
/// A recipient's settings decide whether a queued message reaches them. The rules that matter:
/// login and system messages cannot be muted, the category switch and the in-system switch must
/// both allow a message, and a category with no switch yet must never silently swallow one.
/// </summary>
public sealed class NotificationSettingsTests
{
    private static readonly Guid Recipient = Guid.NewGuid();

    [Fact]
    public void A_new_recipient_accepts_every_category_in_system()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        Assert.Equal(Recipient, settings.UserId);
        Assert.True(settings.Accepts(NotificationType.Session));
        Assert.True(settings.Accepts(NotificationType.Attendance));
        Assert.True(settings.Accepts(NotificationType.Curriculum));
        Assert.True(settings.Accepts(NotificationType.Grades));
    }

    [Fact]
    public void The_channels_nothing_delivers_yet_start_off()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        Assert.True(settings.SendInSystem);
        Assert.False(settings.SendViaEmail);
        Assert.False(settings.SendViaSms);
    }

    [Fact]
    public void Email_is_off_by_default_and_the_recipient_can_turn_it_on()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);
        Assert.False(settings.SendViaEmail);

        settings.Update(
            notifySession: true,
            notifyAttendance: true,
            notifyCurriculum: true,
            notifyGrades: true,
            sendInSystem: true,
            sendViaEmail: true,
            sendViaSms: false
        );

        Assert.True(settings.SendViaEmail);
        Assert.True(settings.Accepts(NotificationType.Attendance));
    }

    [Fact]
    public void Login_and_system_messages_cannot_be_muted()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        settings.Update(
            notifySession: false,
            notifyAttendance: false,
            notifyCurriculum: false,
            notifyGrades: false,
            sendInSystem: false,
            sendViaEmail: false,
            sendViaSms: false
        );

        Assert.True(settings.Accepts(NotificationType.Login));
        Assert.True(settings.Accepts(NotificationType.System));
    }

    [Fact]
    public void A_muted_category_is_refused_while_the_others_pass()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        settings.Update(
            notifySession: false,
            notifyAttendance: true,
            notifyCurriculum: true,
            notifyGrades: true,
            sendInSystem: true,
            sendViaEmail: false,
            sendViaSms: false
        );

        Assert.False(settings.Accepts(NotificationType.Session));
        Assert.True(settings.Accepts(NotificationType.Grades));
    }

    [Fact]
    public void Turning_off_in_system_delivery_refuses_every_mutable_category()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        settings.Update(
            notifySession: true,
            notifyAttendance: true,
            notifyCurriculum: true,
            notifyGrades: true,
            sendInSystem: false,
            sendViaEmail: false,
            sendViaSms: false
        );

        Assert.False(settings.Accepts(NotificationType.Session));
        Assert.False(settings.Accepts(NotificationType.Attendance));
        Assert.False(settings.Accepts(NotificationType.Curriculum));
        Assert.False(settings.Accepts(NotificationType.Grades));
        Assert.True(settings.Accepts(NotificationType.System));
    }

    [Fact]
    public void A_type_with_no_switch_is_not_silently_dropped()
    {
        var settings = UserNotificationSettings.CreateDefault(Recipient);

        Assert.True(settings.Accepts((NotificationType)99));
    }
}
