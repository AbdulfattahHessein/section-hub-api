using Domain.Common;

namespace Domain.Modules.Notifications;

public sealed class UserNotificationSettings : Entity
{
    private UserNotificationSettings(
        Guid id,
        Guid userId,
        bool notifyNewIdeas,
        bool notifyStatusChanged,
        bool notifyCommentsAndLikes,
        bool notifyNewChallenge,
        bool weeklyReport,
        bool sendViaEmail,
        bool sendViaSms,
        bool sendInSystem
    )
    {
        Id = id;
        UserId = userId;
        NotifyNewIdeas = notifyNewIdeas;
        NotifyStatusChanged = notifyStatusChanged;
        NotifyCommentsAndLikes = notifyCommentsAndLikes;
        NotifyNewChallenge = notifyNewChallenge;
        WeeklyReport = weeklyReport;
        SendViaEmail = sendViaEmail;
        SendViaSms = sendViaSms;
        SendInSystem = sendInSystem;
    }

    private UserNotificationSettings() { }

    public Guid UserId { get; private set; }
    public bool NotifyNewIdeas { get; private set; }
    public bool NotifyStatusChanged { get; private set; }
    public bool NotifyCommentsAndLikes { get; private set; }
    public bool NotifyNewChallenge { get; private set; }
    public bool WeeklyReport { get; private set; }
    public bool SendViaEmail { get; private set; }
    public bool SendViaSms { get; private set; }
    public bool SendInSystem { get; private set; }

    public static UserNotificationSettings CreateDefault(Guid userId)
    {
        return new UserNotificationSettings(
            Guid.NewGuid(),
            userId,
            true, // notifyNewIdeas
            true, // notifyStatusChanged
            true, // notifyCommentsAndLikes
            true, // notifyNewChallenge
            true, // weeklyReport
            true, // sendViaEmail
            false, // sendViaSms (default off)
            true // sendInSystem
        );
    }

    public void Update(
        bool notifyNewIdeas,
        bool notifyStatusChanged,
        bool notifyCommentsAndLikes,
        bool notifyNewChallenge,
        bool weeklyReport,
        bool sendViaEmail,
        bool sendViaSms,
        bool sendInSystem
    )
    {
        NotifyNewIdeas = notifyNewIdeas;
        NotifyStatusChanged = notifyStatusChanged;
        NotifyCommentsAndLikes = notifyCommentsAndLikes;
        NotifyNewChallenge = notifyNewChallenge;
        WeeklyReport = weeklyReport;
        SendViaEmail = sendViaEmail;
        SendViaSms = sendViaSms;
        SendInSystem = sendInSystem;
    }
}
