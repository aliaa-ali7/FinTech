using FinTech.Accounts.Domain.Events;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Domain;

/// <summary>
/// A bank account. All changes go through its methods, so its rules can never be bypassed.
/// </summary>
public sealed class Account : AggregateRoot<Guid>
{
    // The currency never changes, so only the amount is state; Balance combines the two.
    private decimal _balanceAmount;

    private Account(Guid ownerId, Iban iban, Currency currency, DateTime createdAtUtc)
        : base(Guid.CreateVersion7())
    {
        OwnerId = ownerId;
        Iban = iban;
        Currency = currency;
        Status = AccountStatus.Active;
        CreatedAtUtc = createdAtUtc;
    }

    // For EF Core, which fills the properties itself.
    private Account()
    {
        Iban = null!;
        Currency = null!;
    }

    public Guid OwnerId { get; private init; }

    public Iban Iban { get; private init; }

    public Currency Currency { get; private init; }

    public Money Balance => Money.Create(_balanceAmount, Currency).Value;

    public AccountStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private init; }

    /// <param name="ownerId">The user who will own the account.</param>
    /// <param name="currency">Currency of the account; it never changes.</param>
    /// <param name="ownersAccounts">All accounts this owner already has.</param>
    /// <param name="nowUtc">Current time.</param>
    public static Result<Account> Open(
        Guid ownerId, Currency currency, IReadOnlyCollection<Account> ownersAccounts, DateTime nowUtc)
    {
        // A frozen account still counts. Otherwise opening a new one would be a way around the freeze.
        if (ownersAccounts.Any(a => a.Currency == currency && a.Status != AccountStatus.Closed))
        {
            return AccountErrors.CurrencyAlreadyUsed;
        }

        var account = new Account(ownerId, Iban.Generate(), currency, nowUtc);
        account.RaiseDomainEvent(new AccountOpened(account.Id, ownerId, account.Iban, currency));
        return account;
    }

    public bool IsOwnedBy(Guid userId) => OwnerId == userId;

    public Result Credit(Money amount)
    {
        if (CheckCanMove(amount) is { } error)
        {
            return error;
        }

        var newBalance = Balance.Add(amount);
        if (newBalance.IsFailure)
        {
            return newBalance.Error;
        }

        _balanceAmount = newBalance.Value.Amount;
        RaiseDomainEvent(new AccountCredited(Id, amount, Balance));
        return Result.Success();
    }

    public Result Debit(Money amount)
    {
        if (CheckCanMove(amount) is { } error)
        {
            return error;
        }

        if (amount.Amount > _balanceAmount)
        {
            return AccountErrors.InsufficientFunds;
        }

        _balanceAmount -= amount.Amount;
        RaiseDomainEvent(new AccountDebited(Id, amount, Balance));
        return Result.Success();
    }

    public Result Freeze()
    {
        if (CheckActive() is { } error)
        {
            return error;
        }

        Status = AccountStatus.Frozen;
        RaiseDomainEvent(new AccountFrozen(Id));
        return Result.Success();
    }

    public Result Unfreeze()
    {
        if (Status != AccountStatus.Frozen)
        {
            return AccountErrors.NotFrozen;
        }

        Status = AccountStatus.Active;
        return Result.Success();
    }

    public Result Close()
    {
        // Active only: closing must not be a way out of a freeze.
        if (CheckActive() is { } error)
        {
            return error;
        }

        if (_balanceAmount != 0)
        {
            return AccountErrors.BalanceNotZero;
        }

        Status = AccountStatus.Closed;
        RaiseDomainEvent(new AccountClosed(Id));
        return Result.Success();
    }

    private Error? CheckActive() => Status switch
    {
        AccountStatus.Frozen => AccountErrors.Frozen,
        AccountStatus.Closed => AccountErrors.Closed,
        _ => null,
    };

    private Error? CheckCanMove(Money amount)
    {
        if (CheckActive() is { } error)
        {
            return error;
        }

        if (amount.Currency != Currency)
        {
            return MoneyErrors.CurrencyMismatch;
        }

        return amount.Amount == 0 ? MoneyErrors.Zero : null;
    }
}
