using Domain.Common;
using Domain.Modules.Academic;
using Domain.Modules.Sections;

namespace Domain.Modules.Swaps;

/// <summary>
/// Lifecycle of a swap proposal: the students confirm, then an administrator
/// decides, and only then are the sections exchanged.
/// </summary>
public enum SwapProposalStatus
{
    AwaitingStudents = 1,
    AwaitingAdmin = 2,
    Executed = 3,
    Rejected = 4,
    Cancelled = 5,
    Expired = 6,
}

/// <summary>
/// One swap cycle found by the matcher: a set of students whose sections form a
/// closed ring (A leaves S1 for S2, B leaves S2 for S3, C leaves S3 for S1).
/// Every participant's target is another participant's current section, so the
/// number of students per section never changes.
/// </summary>
public sealed partial class SwapProposal : Entity
{
    public Guid CourseOfferingId { get; set; }
    public SwapProposalStatus Status { get; set; }

    /// <summary>When the current stage lapses (student confirmation, then admin review).</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Optimistic concurrency guard: two approvals cannot both win.</summary>
    public byte[]? RowVersion { get; set; }

    public CourseOffering CourseOffering { get; set; } = null!;
    public ICollection<SwapProposalParticipant> Participants { get; set; } = [];
    public ICollection<SwapRequest> Requests { get; set; } = [];

    public bool IsOpen =>
        Status is SwapProposalStatus.AwaitingStudents or SwapProposalStatus.AwaitingAdmin;
}

public sealed partial class SwapProposal
{
    public static class Errors
    {
        public static Error NotFound(Guid id) =>
            new NotFoundError(
                $"{nameof(SwapProposal)}.{nameof(NotFound)}",
                $"تعذر العثور على اقتراح التبديل ذي المعرف '{id}'."
            );

        public static Error NotParticipant() =>
            new ForbiddenError(
                $"{nameof(SwapProposal)}.NotParticipant",
                "أنت لست من ضمن هذا الاقتراح."
            );

        public static Error NotAwaitingStudents() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.NotAwaitingStudents",
                "الاقتراح ليس في مرحلة تأكيد الطلاب."
            );

        public static Error AlreadyResponded() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.AlreadyResponded",
                "تم الرد على هذا الاقتراح بالفعل."
            );

        public static Error NotAwaitingAdmin() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.NotAwaitingAdmin",
                "الاقتراح ليس في مرحلة مراجعة الإدارة."
            );

        public static Error NotAllConfirmed() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.NotAllConfirmed",
                "لا يمكن الاعتماد قبل تأكيد كل المشاركين."
            );

        public static Error Expired() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.{nameof(Expired)}",
                "انتهت صلاحية الاقتراح."
            );

        public static Error StaleAssignment() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.StaleAssignment",
                "تغيرت تسكينات أحد المشاركين بعد إنشاء الاقتراح — أُلغي التنفيذ ولم يُنقل أحد."
            );

        public static Error AlreadyEnrolled() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.AlreadyEnrolled",
                "أحد المشاركين مسكن بالفعل في السكشن المطلوب."
            );

        public static Error ConcurrentChange() =>
            new ValidationError(
                $"{nameof(SwapProposal)}.ConcurrentChange",
                "تم تعديل الاقتراح من مكان آخر في نفس اللحظة — أعد المحاولة."
            );
    }
}
