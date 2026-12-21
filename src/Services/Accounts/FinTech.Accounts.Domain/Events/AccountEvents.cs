using FinTech.BuildingBlocks.Domain;

namespace FinTech.Accounts.Domain.Events;

public sealed record AccountOpened(Guid AccountId, Guid OwnerId, Iban Iban, Currency Currency) : DomainEvent;

public sealed record AccountCredited(Guid AccountId, Money Amount, Money NewBalance) : DomainEvent;

public sealed record AccountDebited(Guid AccountId, Money Amount, Money NewBalance) : DomainEvent;

public sealed record AccountFrozen(Guid AccountId) : DomainEvent;

public sealed record AccountClosed(Guid AccountId) : DomainEvent;
