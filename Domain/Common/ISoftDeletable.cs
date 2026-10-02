namespace Domain.Common;

public interface ISoftDeletable
{
    DateTimeOffset? DeletedAtUtc { get; }
    Guid? DeletedBy { get; set; }
    bool IsDeleted { get; }
    void SoftDelete();
    void UndoDelete();
}
