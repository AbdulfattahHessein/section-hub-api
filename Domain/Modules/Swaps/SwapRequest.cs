using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Identity;
using Domain.Modules.Sections;

namespace Domain.Modules.Swaps;

/// <summary>
/// Lifecycle of a swap request. Values are persisted as integers; only the
/// active ones (Pending, InProposal) count against the one-request-per-offering rule.
/// </summary>
public enum SwapRequestStatus
{
    Pending = 1,
    InProposal = 2,
    Fulfilled = 3,
    Cancelled = 4,
    Rejected = 5,
    Expired = 6,
}

/// <summary>
/// A student asking to leave the section they are enrolled in for another one
/// of the same offering. It is a wish, not a move: nothing changes until a
/// proposal is accepted by everyone and approved.
/// </summary>
public sealed partial class SwapRequest : Entity
{
    public Guid StudentId { get; set; }
    public Guid CourseOfferingId { get; set; }

    /// <summary>The section the student was enrolled in when they asked.</summary>
    public Guid FromSectionId { get; set; }

    /// <summary>The section they want to move to.</summary>
    public Guid ToSectionId { get; set; }

    public SwapRequestStatus Status { get; set; }

    /// <summary>The proposal holding this request while it is InProposal; null otherwise.</summary>
    public Guid? ProposalId { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public User Student { get; set; } = null!;
    public CourseOffering CourseOffering { get; set; } = null!;
    public Section FromSection { get; set; } = null!;
    public Section ToSection { get; set; } = null!;
    public SwapProposal? Proposal { get; set; }

    /// <summary>A request that may still take part in a match.</summary>
    public bool IsActive =>
        Status is SwapRequestStatus.Pending or SwapRequestStatus.InProposal;
}

public sealed partial class SwapRequest
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(SwapRequest)}.{nameof(NotFound)}",
                $"تعذر العثور على طلب التبديل ذي المعرف '{id}'."
            );

        public static Error NotEnrolled() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.NotEnrolled",
                "أنت غير مسكن في هذا السكشن حالياً."
            );

        public static Error SameSection() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.SameSection",
                "لا يمكن طلب الانتقال إلى نفس السكشن الحالي."
            );

        public static Error DifferentOffering() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.DifferentOffering",
                "التبديل يكون بين سكاشن من نفس الطرح فقط."
            );

        public static Error AlreadyActive() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.AlreadyActive",
                "لديك طلب تبديل نشط بالفعل لهذا المقرر."
            );

        public static Error NotCancellable() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.NotCancellable",
                "لا يمكن إلغاء الطلب في حالته الحالية — إن كان في اقتراح فارفضه أولاً."
            );

        public static Error Expired() =>
            new ValidationError(
                $"{nameof(SwapRequest)}.{nameof(Expired)}",
                "انتهت صلاحية طلب التبديل."
            );
    }
}
