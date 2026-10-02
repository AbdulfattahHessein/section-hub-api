using Domain.Modules.Notifications;

namespace Application.Features.Notifications;

public sealed record NotificationDto(
    Guid Id,
    NotificationType Type,
    string Title,
    string Message,
    Guid? RelatedEntityId,
    string? RelatedEntityType,
    string? Route,
    bool IsRead,
    DateTimeOffset CreatedAtUtc
);
