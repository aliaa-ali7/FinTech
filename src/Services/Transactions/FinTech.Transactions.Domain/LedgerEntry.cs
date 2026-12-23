using FinTech.BuildingBlocks.Domain;

namespace FinTech.Transactions.Domain;

/// <summary>
/// One side of a booking: positive if the account receives money, negative if it gives money.
/// Entries are never changed; a mistake is corrected by a new transaction.
/// </summary>
public sealed class LedgerEntry : Entity<Guid>
{
    /// <summary>
    /// Stands for the world outside the bank. Deposits come from it and withdrawals go to it, so
    /// every booking has two sides.
    /// </summary>
    public static readonly Guid ExternalCashAccountId = new("00000000-0000-0000-0000-0000000000ca");

    internal LedgerEntry(Guid transactionId, Guid accountId, decimal amount, Currency currency, DateTime createdAtUtc)
        : base(Guid.CreateVersion7())
    {
        TransactionId = transactionId;
        AccountId = accountId;
        Amount = amount;
        Currency = currency;
        CreatedAtUtc = createdAtUtc;
    }

    // For EF Core.
    private LedgerEntry() => Currency = null!;

    public Guid TransactionId { get; private init; }

    public Guid AccountId { get; private init; }

    public decimal Amount { get; private init; }

    public Currency Currency { get; private init; }

    public DateTime CreatedAtUtc { get; private init; }
}
