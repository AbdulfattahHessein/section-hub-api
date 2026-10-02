namespace Domain.Common;

public interface IAuditable
{
    DateTimeOffset CreatedAt { get; init; }
    Guid? CreatedBy { get; }
    DateTimeOffset? UpdatedAt { get; }
    Guid? UpdatedBy { get; }
}
