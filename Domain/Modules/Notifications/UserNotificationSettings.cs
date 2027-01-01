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

    /// <summary>
    /// Bonus points, awarded or revoked. Ordinary grade entry deliberately sends nothing: a grade
    /// is typed one cell at a time while the sheet is still being filled, students hold no
    /// permission to read their grades, and an email cannot be taken back - so the notice a
    /// student gets is the one staff chose to send, not a keystroke.
    /// </summary>
    public bool NotifyGrades { get; private set; }

    /// <summary>In-system delivery: the rows plus their SignalR push.</summary>
    public bool SendInSystem { get; private set; }

    /// <summary>
    /// Email is a second delivery channel over the same categories: the channel switch and
    /// the category switch both have to allow it. Off by default - a message that leaves the
    /// system is consent, not a default.
    /// </summary>
    public bool SendViaEmail { get; private set; }

    /// <summary>Declared, not delivered yet — off by default: a paid channel, opt-in only.</summary>
    public bool SendViaSms { get; private set; }

    /// <summary>
    /// Where a notification email goes. Separate from the login address on purpose: the roster
    /// import generates a placeholder login (code@sectionhub.local) that no mailbox answers, so
    /// a student can name a real mailbox without changing how they sign in.
    /// </summary>
    public string? NotificationEmail { get; private set; }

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

    /// <summary>
    /// Whether the same notification may also go out by email. Login and System messages are
    /// routine and never emailed, whatever the switches say.
    /// </summary>
    public bool AcceptsViaEmail(NotificationType type) =>
        SendViaEmail
        && type is not (NotificationType.Login or NotificationType.System)
        && IsCategoryEnabled(type);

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
            // Off like SMS: an email to a student goes out in the faculty's name, so nobody gets
            // one until someone chose to send it.
            sendViaEmail: false,
            sendViaSms: false // Default off — costs money, opt-in only.
        );
    }

    /// <summary>
    /// The defaults with a mailbox already named — what a class list that carries addresses
    /// creates. Only the address changes: the channel stays off until the student switches it on,
    /// so an imported address is a place a notice could go, not a permission to send one.
    /// </summary>
    public static UserNotificationSettings CreateDefaultWithEmail(Guid userId, string address)
    {
        var settings = CreateDefault(userId);
        settings.SetNotificationEmail(address);
        return settings;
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

    /// <summary>Names the mailbox notification email goes to; null clears it.</summary>
    public void SetNotificationEmail(string? address) =>
        NotificationEmail = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
}
