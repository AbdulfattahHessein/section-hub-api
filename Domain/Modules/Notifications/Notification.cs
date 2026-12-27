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
