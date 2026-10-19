using Domain.Common;

namespace Domain.Modules.Notifications;

/// <summary>
/// Per-recipient notification preferences. The category switches mirror
/// <see cref="NotificationType"/> (Login and System announcements cannot be
/// muted and therefore have no switch).
/// </summary>
public sealed class UserNotificationSettings : Entity
{
    private UserNotificationSettings(
        Guid id,
        Guid userId,
        bool notifySession,
        bool notifyAttendance,
        bool notifyCurriculum,
        bool notifyGrades,
        bool sendInSystem,
        bool sendViaEmail,
        bool sendViaSms
    )
    {
        Id = id;
        UserId = userId;
        NotifySession = notifySession;
        NotifyAttendance = notifyAttendance;
        NotifyCurriculum = notifyCurriculum;
        NotifyGrades = notifyGrades;
        SendInSystem = sendInSystem;
        SendViaEmail = sendViaEmail;
        SendViaSms = sendViaSms;
    }

    private UserNotificationSettings() { }

    public Guid UserId { get; private set; }

    /// <summary>Session created, moved, cancelled or substituted.</summary>
    public bool NotifySession { get; private set; }

    /// <summary>Absence warnings and threshold alerts.</summary>
    public bool NotifyAttendance { get; private set; }

    /// <summary>Notices, resources and week publications.</summary>
    public bool NotifyCurriculum { get; private set; }

    /// <summary>Grade entries and year-work totals.</summary>
    public bool NotifyGrades { get; private set; }

    /// <summary>In-system delivery: the rows plus their SignalR push.</summary>
    public bool SendInSystem { get; private set; }

    /// <summary>
    /// Declared, not delivered yet — off by default like <see cref="SendViaSms"/>. Nothing
    /// sends email today, so a true here would be a value no recipient ever chose reading as
    /// consent to messages that leave the system. Whoever wires the channel settles the
    /// default then, with the switch in front of the recipient.
    /// </summary>
    public bool SendViaEmail { get; private set; }

    /// <summary>Declared, not delivered yet — off by default: a paid channel, opt-in only.</summary>
    public bool SendViaSms { get; private set; }

    /// <summary>
    /// Whether this recipient accepts an in-system notification of the given type.
    /// <see cref="NotificationType.Login"/> and <see cref="NotificationType.System"/> are
    /// never mutable, so they are always accepted. Unknown future types default to accepted —
    /// a recipient is never silently muted by a category they have no switch for.
    /// </summary>
    public bool Accepts(NotificationType type)
    {
        if (type is NotificationType.Login or NotificationType.System)
            return true;

        return SendInSystem && IsCategoryEnabled(type);
    }

    private bool IsCategoryEnabled(NotificationType type) =>
        type switch
        {
            NotificationType.Session => NotifySession,
            NotificationType.Attendance => NotifyAttendance,
            NotificationType.Curriculum => NotifyCurriculum,
            NotificationType.Grades => NotifyGrades,
            _ => true,
        };

    public static UserNotificationSettings CreateDefault(Guid userId)
    {
        return new UserNotificationSettings(
            Guid.NewGuid(),
            userId,
            notifySession: true,
            notifyAttendance: true,
            notifyCurriculum: true,
            notifyGrades: true,
            sendInSystem: true,
            sendViaEmail: false, // Nothing delivers it yet; opt in when the channel exists.
            sendViaSms: false // Default off — costs money, opt-in only.
        );
    }

    public void Update(
        bool notifySession,
        bool notifyAttendance,
        bool notifyCurriculum,
        bool notifyGrades,
        bool sendInSystem,
        bool sendViaEmail,
        bool sendViaSms
    )
    {
        NotifySession = notifySession;
        NotifyAttendance = notifyAttendance;
        NotifyCurriculum = notifyCurriculum;
        NotifyGrades = notifyGrades;
        SendInSystem = sendInSystem;
        SendViaEmail = sendViaEmail;
        SendViaSms = sendViaSms;
    }
}
