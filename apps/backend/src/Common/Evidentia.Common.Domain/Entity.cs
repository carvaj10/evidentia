namespace Evidentia.Common.Domain;

// Base class for every aggregate/entity with its own identity.
//
// Id is a UUID v7 (time-ordered, so inserts stay index-friendly) and is the same value exposed
// in the API and in the JSON contracts (packages/contracts: "id": uuid) - there is no separate
// internal bigint key to keep in sync.
public abstract class Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    protected Entity()
    {
    }

    public Guid Id { get; protected init; } = Guid.CreateVersion7();

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    // Expression-bodied on purpose: EF Core does not map it, so no Ignore() is needed.
    public IReadOnlyCollection<IDomainEvent> DomainEvents => _domainEvents.ToList();

    // Called only by AuditableEntitySaveChangesInterceptor - never from business code.
    public void SetCreatedAt(DateTime utcNow) => CreatedAt = utcNow;

    public void SetUpdatedAt(DateTime utcNow) => UpdatedAt = utcNow;

    public void ClearDomainEvents()
    {
        _domainEvents.Clear();
    }

    protected void Raise(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
    }
}
