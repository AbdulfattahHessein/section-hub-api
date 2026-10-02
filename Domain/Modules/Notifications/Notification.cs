using Domain.Common;
using Domain.Modules.Notifications;

namespace Domain.Notifications;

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
