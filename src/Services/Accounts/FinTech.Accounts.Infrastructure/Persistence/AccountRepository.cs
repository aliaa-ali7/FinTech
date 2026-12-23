using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Application.Operations;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Results;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FinTech.Accounts.Infrastructure.Persistence;

internal sealed class AccountRepository : IAccountRepository
{
    private const int SqlServerDeadlock = 1205;

    private readonly AccountsDbContext _dbContext;

    public AccountRepository(AccountsDbContext dbContext) => _dbContext = dbContext;

    public Task<Account?> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        _dbContext.Accounts.SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

    public async Task<IReadOnlyList<Account>> ListByOwnerAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await _dbContext.Accounts
            .Where(account => account.OwnerId == ownerId)
            .OrderBy(account => account.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<Account?> FindByIbanAsync(Iban iban, CancellationToken cancellationToken) =>
        _dbContext.Accounts.SingleOrDefaultAsync(account => account.Iban == iban, cancellationToken);

    public void Add(Account account) => _dbContext.Accounts.Add(account);

    public Task<ProcessedOperation?> FindOperationAsync(Guid operationId, CancellationToken cancellationToken) =>
        _dbContext.ProcessedOperations.AsNoTracking()
            .SingleOrDefaultAsync(operation => operation.OperationId == operationId, cancellationToken);

    public void AddOperation(ProcessedOperation operation) => _dbContext.ProcessedOperations.Add(operation);

    public async Task<IAccountLock> LockAsync(IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken)
    {
        var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (_dbContext.Database.IsSqlServer()) // unit tests on SQLite run one request at a time
        {
            // Always in the same order: two opposite transfers can then never wait for each other.
            foreach (var accountId in accountIds.Distinct().Order())
            {
                await _dbContext.Database.ExecuteSqlAsync(
                    $"SELECT 1 FROM Accounts WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE Id = {accountId}",
                    cancellationToken);
            }
        }

        return new AccountLock(transaction);
    }

    public void DiscardChanges() => _dbContext.ChangeTracker.Clear();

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
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: SqlServerDeadlock })
        {
            return AccountErrors.ConcurrencyConflict;
        }
        catch (DbUpdateException)
        {
            // Two "open account" requests at once: the unique index stopped the second one.
            foreach (var added in Added<Account>())
            {
                if (await HasOpenAccountAsync(added, cancellationToken))
                {
                    return AccountErrors.CurrencyAlreadyUsed;
                }
            }

            // The same operation twice at once: the primary key stopped the second one.
            foreach (var added in Added<ProcessedOperation>())
            {
                if (await FindOperationAsync(added.OperationId, cancellationToken) is not null)
                {
                    return AccountErrors.ConcurrencyConflict;
                }
            }

            throw;
        }
    }

    private sealed class AccountLock : IAccountLock
    {
        private readonly IDbContextTransaction _transaction;

        public AccountLock(IDbContextTransaction transaction) => _transaction = transaction;

        public Task CommitAsync(CancellationToken cancellationToken) => _transaction.CommitAsync(cancellationToken);

        // Without a commit, this rolls back.
        public ValueTask DisposeAsync() => _transaction.DisposeAsync();
    }

    private List<T> Added<T>()
        where T : class =>
        [.. _dbContext.ChangeTracker.Entries<T>().Where(e => e.State == EntityState.Added).Select(e => e.Entity)];

    private Task<bool> HasOpenAccountAsync(Account added, CancellationToken cancellationToken) =>
        _dbContext.Accounts.AnyAsync(
            account => account.Id != added.Id &&
                account.OwnerId == added.OwnerId &&
                account.Currency == added.Currency &&
                account.Status != AccountStatus.Closed,
            cancellationToken);
}
