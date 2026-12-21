namespace FinTech.BuildingBlocks.Domain;

/// <summary>
/// Marker for something meaningful that happened inside an aggregate.
/// </summary>
public interface IDomainEvent
{
    Guid Id { get; }

    DateTime OccurredOnUtc { get; }
}
