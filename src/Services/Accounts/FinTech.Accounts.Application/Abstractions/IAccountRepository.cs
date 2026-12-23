using FinTech.Accounts.Application.Operations;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Abstractions;

public interface IAccountRepository
{
    Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>All accounts of the owner, closed ones included, oldest first.</summary>
    Task<IReadOnlyList<Account>> ListByOwnerAsync(Guid ownerId, CancellationToken cancellationToken);

    Task<Account?> FindByIbanAsync(Iban iban, CancellationToken cancellationToken);

    void Add(Account account);

    Task<ProcessedOperation?> FindOperationAsync(Guid operationId, CancellationToken cancellationToken);

    void AddOperation(ProcessedOperation operation);

    /// <summary>
    /// Starts a database transaction that locks these accounts until it ends, so operations on the
    /// same account wait for each other instead of failing and retrying. Nothing is kept unless the
    /// lock is committed.
    /// </summary>
    Task<IAccountLock> LockAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    /// <summary>Forgets everything loaded or added since the last save.</summary>
    void DiscardChanges();

    /// <summary>
    /// Saves everything in one database transaction. Fails with a Conflict error if another request
    /// changed the same account, opened an account in the same currency, or processed the same
    /// operation in the meantime.
    /// </summary>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IAccountLock : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
