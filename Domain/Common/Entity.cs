using System.Runtime.CompilerServices;

namespace Domain.Common;

public interface IBaseEntity<TKey>
    where TKey : struct, IEquatable<TKey>
{
    TKey Id { get; }
}

public abstract class Entity : BaseEntity<Guid>
{
    public override Guid Id { get; init; } = Guid.CreateVersion7();
}

public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}

public abstract class BaseEntity<TKey> : IAuditable, IBaseEntity<TKey>
    where TKey : struct, IEquatable<TKey>
{
    public virtual TKey Id { get; init; } = default;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? UpdatedBy { get; set; }

    public override bool Equals(object? obj)
    {
        if (obj is not BaseEntity<TKey> other)
            return false;
        if (ReferenceEquals(this, other))
            return true;
        if (GetType() != other.GetType())
            return false;
        if (Id.Equals(default) || other.Id.Equals(default))
            return false;
        return Id.Equals(other.Id);
    }

    public override int GetHashCode() =>
        Id.Equals(default) ? RuntimeHelpers.GetHashCode(this) : HashCode.Combine(GetType(), Id);

    public static bool operator ==(BaseEntity<TKey>? left, BaseEntity<TKey>? right) =>
        left is null ? right is null : left.Equals(right);

    public static bool operator !=(BaseEntity<TKey>? left, BaseEntity<TKey>? right) =>
        !( left == right );

    public override string ToString() => $"{GetType().Name} [Id: {Id}]";
}

public abstract class AggregateRoot : AggregateRoot<Guid>
{
    public override Guid Id { get; init; } = Guid.CreateVersion7();
};

public abstract class AggregateRoot<TKey> : BaseEntity<TKey>, IHasDomainEvents
    where TKey : struct, IEquatable<TKey>
{
    private readonly List<IDomainEvent> _domainEvents = [];
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents;

    public void ClearDomainEvents() => _domainEvents.Clear();

    protected void AddDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }
}
