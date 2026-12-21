namespace FinTech.BuildingBlocks.Domain;

/// <summary>
/// Base record for domain events. Records give value semantics and immutability for free.
/// </summary>
public abstract record DomainEvent : IDomainEvent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public DateTime OccurredOnUtc { get; init; } = DateTime.UtcNow;
}
