using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Domain;

namespace FinTech.Transactions.Application.Abstractions;

public interface ITransactionStore
{
    Task<Transaction?> FindByKeyAsync(Guid userId, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>Finds a transaction the user may see: an own one, or a completed transfer received.</summary>
    Task<Transaction?> FindVisibleAsync(Guid transactionId, Guid userId, CancellationToken cancellationToken);

    /// <summary>Newest first, with the total number of matches.</summary>
    Task<(IReadOnlyList<Transaction> Items, int TotalCount)> ListVisibleAsync(
        Guid userId, TransactionFilter filter, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>
    /// Completed money in and out of the user's accounts per UTC day and currency, oldest first.
    /// Days without movement are left out.
    /// </summary>
    Task<IReadOnlyList<MoneyFlow>> SummarizeAsync(
        Guid userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken);

    /// <summary>False if the user already has a transaction with this idempotency key.</summary>
    Task<bool> TryAddAsync(Transaction transaction, CancellationToken cancellationToken);

    /// <summary>
    /// Like <see cref="TryAddAsync"/> for money that leaves an account. <paramref name="create"/> gets
    /// the amount that already left since <paramref name="sinceUtc"/> (pending ones included). Requests
    /// for the same account wait for each other, so together they cannot exceed the limit.
    /// </summary>
    Task<Result<AddOutcome>> TryAddOutgoingAsync(
        Guid sourceAccountId,
        DateTime sinceUtc,
        Func<decimal, Result<Transaction>> create,
        CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <param name="Transaction">The new transaction.</param>
/// <param name="Added">False if the idempotency key was already used, so nothing was added.</param>
public sealed record AddOutcome(Transaction Transaction, bool Added);

/// <summary>Optional conditions for the history. Null means "any".</summary>
/// <param name="Search">Part of a transaction reference (6+ characters), or an exact amount.</param>
public sealed record TransactionFilter(
    Guid? AccountId = null,
    TransactionType? Type = null,
    TransactionStatus? Status = null,
    DateTime? FromUtc = null,
    DateTime? ToUtcExclusive = null,
    string? Search = null);

/// <summary>Money that came into and left the user's accounts on one day, in one currency.</summary>
public sealed record MoneyFlow(DateOnly Date, Currency Currency, decimal MoneyIn, decimal MoneyOut);
