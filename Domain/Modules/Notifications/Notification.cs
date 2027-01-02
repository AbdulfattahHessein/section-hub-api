using Domain.Common;

namespace Domain.Modules.Notifications;

public sealed partial class Notification : Entity
{
    private Notification(
        Guid id,
        Guid userId,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId,
        string? relatedEntityType
    )
    {
        Id = id;
        UserId = userId;
        Type = type;
        Title = title;
        Message = message;
        RelatedEntityId = relatedEntityId;
        RelatedEntityType = relatedEntityType;
        IsRead = false;
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    public Guid UserId { get; private set; }
    public NotificationType Type { get; private set; }
    public string Title { get; private set; }
    public string Message { get; private set; }
    public Guid? RelatedEntityId { get; private set; }
    public string? RelatedEntityType { get; private set; }
    public bool IsRead { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// How many times the event this notice stands for has happened. One for everything except
    /// the sign-in record, which is one row per person per day that counts itself: ninety-two
    /// rows saying "you signed in" buried the two that asked for anything.
    /// </summary>
    public int Count { get; private set; } = 1;

    public static Notification Create(
        Guid userId,
        NotificationType type,
        string title,
        string message,
        Guid? relatedEntityId = null,
        string? relatedEntityType = null
    )
    {
        return new Notification(
            Guid.NewGuid(),
            userId,
            type,
            title,
            message,
            relatedEntityId,
            relatedEntityType
        );
    }

    public void MarkAsRead()
    {
        IsRead = true;
    }

    /// <summary>
    /// The same event again, on the notice that already stands for it: one more sign-in today,
    /// said by the row that already says so. The row moves back to the top and reads unread,
    /// because the newest sign-in is the one worth seeing.
    /// </summary>
    public void Bump()
    {
        Count++;
        IsRead = false;
        CreatedAtUtc = DateTimeOffset.UtcNow;
        (Title, Message) = LoginSummary(Count);
    }

    /// <summary>
    /// What the sign-in row says, in the reader's words: one is a sentence, several is a count.
    /// Arabic counts by the number's place — three to ten take the plural, eleven and up the
    /// singular — so the sentence is built here rather than glued together at the call site.
    /// </summary>
    public static (string Title, string Message) LoginSummary(int count) =>
        count switch
        {
            <= 1 => ("تسجيل الدخول", "تم تسجيل الدخول إلى حسابك بنجاح."),
            <= 10 => ("تسجيل الدخول", $"{count} عمليات دخول النهاردة."),
            _ => ("تسجيل الدخول", $"{count} عملية دخول النهاردة."),
        };

    /// <summary>
    /// Replaces the words of a notice already sent, for a correction that has to reach the reader
    /// in the row they still hold. The event it describes does not change; only what it says.
    /// </summary>
    public void Rewrite(string title, string message)
    {
        Title = title;
        Message = message;
    }
}

public sealed partial class Notification
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(Notification)}.{nameof(NotFound)}",
                $"تعذر العثور على الإشعار ذي المعرف '{id}'."
            );
    }
}
