namespace Domain.Modules.Notifications;

/// <summary>
/// Categories of user-facing notifications. Keep values stable — they are
/// persisted as integers in the Notifications table.
/// </summary>
public enum NotificationType
{
    /// <summary>Auth-related events (e.g. a successful login).</summary>
    Login = 1,

    /// <summary>Scheduling: session created, moved, cancelled or substituted.</summary>
    Session = 2,

    /// <summary>Attendance: absence warnings and threshold alerts.</summary>
    Attendance = 3,

    /// <summary>Curriculum: notices, resources and week publications.</summary>
    Curriculum = 4,

    /// <summary>Grades: grade entries and year-work totals published to students.</summary>
    Grades = 5,

    /// <summary>Fallback for system-level announcements.</summary>
    System = 6,

    /// <summary>Section exchanges: a proposal was found, changed or executed.</summary>
    Swap = 7,
}
