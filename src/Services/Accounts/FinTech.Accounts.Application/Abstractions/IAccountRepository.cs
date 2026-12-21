using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Abstractions;

public interface IAccountRepository
{
    Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>All accounts of the owner, closed ones included, oldest first.</summary>
    Task<IReadOnlyList<Account>> ListByOwnerAsync(Guid ownerId, CancellationToken cancellationToken);

    void Add(Account account);

    /// <summary>
    /// Fails with a Conflict error if another request changed the same account, or opened an
    /// account in the same currency, in the meantime.
    /// </summary>
    Task<Result> SaveChangesAsync(CancellationToken cancellationToken);
}
