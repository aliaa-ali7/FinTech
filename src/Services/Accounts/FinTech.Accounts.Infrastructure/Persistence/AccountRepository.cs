using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Results;
using Microsoft.EntityFrameworkCore;

namespace FinTech.Accounts.Infrastructure.Persistence;

internal sealed class AccountRepository : IAccountRepository
{
    private readonly AccountsDbContext _dbContext;

    public AccountRepository(AccountsDbContext dbContext) => _dbContext = dbContext;

    public Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        _dbContext.Accounts.SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public async Task<IReadOnlyList<Account>> ListByOwnerAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await _dbContext.Accounts
            .Where(account => account.OwnerId == ownerId)
            .OrderBy(account => account.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public void Add(Account account) => _dbContext.Accounts.Add(account);

    public async Task<Result> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            // The RowVersion we read is no longer the current one: someone else saved first.
            return AccountErrors.ConcurrencyConflict;
        }
        catch (DbUpdateException exception)
        {
            // Two "open account" requests at once: the unique index stopped the second one.
            foreach (var entry in exception.Entries)
            {
                if (entry.Entity is Account added && await HasOpenAccountAsync(added, cancellationToken))
                {
                    return AccountErrors.CurrencyAlreadyUsed;
                }
            }

            throw;
        }
    }

    private Task<bool> HasOpenAccountAsync(Account added, CancellationToken cancellationToken) =>
        _dbContext.Accounts.AnyAsync(
            account => account.Id != added.Id &&
                account.OwnerId == added.OwnerId &&
                account.Currency == added.Currency &&
                account.Status != AccountStatus.Closed,
            cancellationToken);
}
