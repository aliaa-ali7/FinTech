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
        Guid userId, Guid? accountId, int page, int pageSize, CancellationToken cancellationToken);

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
