using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Transactions.Domain;

/// <summary>
/// One movement of money. It is recorded as Pending before any balance changes, and ends as
/// Completed (with ledger entries) or Failed (with a reason).
/// </summary>
public sealed class Transaction : AggregateRoot<Guid>
{
    private readonly List<LedgerEntry> _ledgerEntries = [];

    private Transaction(
        RequestContext request, TransactionType type, Money amount, AccountRef? source, AccountRef? destination)
        : base(Guid.CreateVersion7())
    {
        UserId = request.UserId;
        IdempotencyKey = request.IdempotencyKey;
        RequestHash = request.RequestHash;
        CreatedAtUtc = request.NowUtc;
        Type = type;
        Amount = amount;
        SourceAccountId = source?.Id;
        DestinationAccountId = destination?.Id;
        RecipientId = type == TransactionType.Transfer ? destination!.OwnerId : null;
        Status = TransactionStatus.Pending;
    }

    // For EF Core.
    private Transaction()
    {
        IdempotencyKey = string.Empty;
        RequestHash = string.Empty;
        Amount = null!;
    }

    /// <summary>The user who asked for it.</summary>
    public Guid UserId { get; private init; }

    /// <summary>Owner of the destination account of a transfer, who sees it once it is completed.</summary>
    public Guid? RecipientId { get; private init; }

    public string IdempotencyKey { get; private init; }

    public string RequestHash { get; private init; }

    public TransactionType Type { get; private init; }

    public Money Amount { get; private init; }

    public Guid? SourceAccountId { get; private init; }

    public Guid? DestinationAccountId { get; private init; }

    public TransactionStatus Status { get; private set; }

    public string? FailureCode { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTime CreatedAtUtc { get; private init; }

    public DateTime? CompletedAtUtc { get; private set; }

    public IReadOnlyCollection<LedgerEntry> LedgerEntries => _ledgerEntries.AsReadOnly();

    public static Result<Transaction> Deposit(RequestContext request, AccountRef account, decimal amount)
    {
        var money = PositiveMoney(amount, account.Currency);

        return money.IsFailure
            ? money.Error
            : new Transaction(request, TransactionType.Deposit, money.Value, source: null, account);
    }

    public static Result<Transaction> Withdraw(
        RequestContext request, AccountRef account, decimal amount, DailyAllowance allowance)
    {
        var money = PositiveMoney(amount, account.Currency);
        if (money.IsFailure)
        {
            return money.Error;
        }

        return allowance.Allows(money.Value)
            ? new Transaction(request, TransactionType.Withdrawal, money.Value, account, destination: null)
            : TransactionErrors.DailyLimitExceeded;
    }

    public static Result<Transaction> Transfer(
        RequestContext request, AccountRef source, AccountRef destination, decimal amount, DailyAllowance allowance)
    {
        if (source.Id == destination.Id)
        {
            return TransactionErrors.SameAccount;
        }

        if (source.Currency != destination.Currency)
        {
            return MoneyErrors.CurrencyMismatch;
        }

        var money = PositiveMoney(amount, source.Currency);
        if (money.IsFailure)
        {
            return money.Error;
        }

        return allowance.Allows(money.Value)
            ? new Transaction(request, TransactionType.Transfer, money.Value, source, destination)
            : TransactionErrors.DailyLimitExceeded;
    }

    /// <summary>The balances have changed: write both sides of the booking.</summary>
    public void Complete(DateTime nowUtc)
    {
        EnsurePending();

        Status = TransactionStatus.Completed;
        CompletedAtUtc = nowUtc;

        // Double entry: what one side gives, the other side gets. The sum is always zero.
        Book(SourceAccountId ?? LedgerEntry.ExternalCashAccountId, -Amount.Amount, nowUtc);
        Book(DestinationAccountId ?? LedgerEntry.ExternalCashAccountId, Amount.Amount, nowUtc);
    }

    /// <summary>The balances have certainly not changed.</summary>
    public void Fail(Error reason)
    {
        EnsurePending();

        Status = TransactionStatus.Failed;
        FailureCode = reason.Code;
        FailureReason = reason.Message;
    }

    private void Book(Guid accountId, decimal amount, DateTime nowUtc) =>
        _ledgerEntries.Add(new LedgerEntry(Id, accountId, amount, Amount.Currency, nowUtc));

    // Completed and Failed are final. Getting here twice is a bug, not something a user can cause.
    private void EnsurePending()
    {
        if (Status != TransactionStatus.Pending)
        {
            throw new InvalidOperationException($"Transaction {Id} is already {Status}.");
        }
    }

    private static Result<Money> PositiveMoney(decimal amount, Currency currency) =>
        amount == 0 ? MoneyErrors.Zero : Money.Create(amount, currency);
}
