using Domain.Modules.Notifications;
using MediatR;

namespace Application.Modules.Notifications;

/// <summary>
/// The durable intent behind one dispatch: who should be told what. It is written to the
/// outbox inside the caller's unit of work and replayed by the pump, so a notification
/// survives a crash between the business change and its delivery.
/// </summary>
/// <remarks>
/// Every delivery channel subscribes to this one event, which is why the payload carries the
/// whole intent rather than a single recipient: an in-system row
/// (<see cref="NotificationRequestedHandler"/>), an email, and an SMS are three reactions to
/// the same fact, and each decides for itself whether the recipient asked for it.
/// </remarks>
public sealed record NotificationRequested(
    Guid[] RecipientUserIds,
    NotificationType Type,
    string Title,
    string Message,
    Guid? RelatedEntityId = null,
    string? RelatedEntityType = null
) : INotification;
