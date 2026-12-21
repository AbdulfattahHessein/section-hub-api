using Application.Services.Notifications;
using Domain.Modules.Notifications;
using Domain.Modules.Swaps;

namespace Application.Modules.Swaps.Common;

/// <summary>
/// The words the swap workflow sends out. Every message is dispatched through the
/// outbox, so it commits with the status change it describes.
/// </summary>
internal static class SwapNotifications
{
    public static Task ProposalCreatedAsync(
        INotificationDispatcher notifications,
        IReadOnlyCollection<Guid> studentIds,
        string offeringLabel,
        Guid proposalId,
        CancellationToken ct
    ) =>
        notifications.NotifyManyAsync(
            studentIds,
            NotificationType.Swap,
            "اقتراح تبديل سكشن",
            $"تم إيجاد اقتراح تبديل لك في {offeringLabel}. راجعه ووافق أو ارفض.",
            proposalId,
            nameof(SwapProposal),
            ct
        );

    public static Task ProposalCancelledAsync(
        INotificationDispatcher notifications,
        IReadOnlyCollection<Guid> studentIds,
        string offeringLabel,
        Guid proposalId,
        CancellationToken ct
    ) =>
        notifications.NotifyManyAsync(
            studentIds,
            NotificationType.Swap,
            "إلغاء اقتراح تبديل",
            $"أُلغي اقتراح التبديل في {offeringLabel} — سيعود الطلب المتاح للمطابقة من جديد.",
            proposalId,
            nameof(SwapProposal),
            ct
        );

    public static Task ProposalExecutedAsync(
        INotificationDispatcher notifications,
        IReadOnlyCollection<Guid> studentIds,
        string offeringLabel,
        Guid proposalId,
        CancellationToken ct
    ) =>
        notifications.NotifyManyAsync(
            studentIds,
            NotificationType.Swap,
            "تم تبديل السكشن",
            $"تم تنفيذ تبديل السكشن في {offeringLabel} بنجاح.",
            proposalId,
            nameof(SwapProposal),
            ct
        );
}
