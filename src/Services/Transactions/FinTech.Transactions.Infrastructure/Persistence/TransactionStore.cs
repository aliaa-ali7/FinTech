using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Infrastructure.Persistence;

internal sealed class TransactionStore : ITransactionStore
{
    private const int LockTimeoutError = 50001;

    private static readonly Error _accountBusy = Error.Unavailable(
        "Transaction.AccountBusy", "Too many operations on this account right now. Please try again.");

    private readonly TransactionsDbContext _dbContext;
    private readonly ILogger<TransactionStore> _logger;

    public TransactionStore(TransactionsDbContext dbContext, ILogger<TransactionStore> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public Task<Transaction?> FindByKeyAsync(
        Guid userId, string idempotencyKey, CancellationToken cancellationToken) =>
        _dbContext.Transactions.AsNoTracking().SingleOrDefaultAsync(
            t => t.UserId == userId && t.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<Transaction?> FindVisibleAsync(
        Guid transactionId, Guid userId, CancellationToken cancellationToken) =>
        VisibleTo(userId).SingleOrDefaultAsync(t => t.Id == transactionId, cancellationToken);

    public async Task<(IReadOnlyList<Transaction> Items, int TotalCount)> ListVisibleAsync(
        Guid userId, Guid? accountId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = VisibleTo(userId);
        if (accountId is not null)
        {
            query = query.Where(t => t.SourceAccountId == accountId || t.DestinationAccountId == accountId);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedAtUtc).ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> TryAddAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        _dbContext.Transactions.Add(transaction);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            _dbContext.ChangeTracker.Clear();
            if (await FindByKeyAsync(transaction.UserId, transaction.IdempotencyKey, cancellationToken) is not null)
            {
                return false;
            }

            throw;
        }
    }

    public async Task<Result<AddOutcome>> TryAddOutgoingAsync(
        Guid sourceAccountId,
        DateTime sinceUtc,
        Func<decimal, Result<Transaction>> create,
        CancellationToken cancellationToken)
    {
        await using var databaseTransaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        if (!await TryLockAccountAsync(sourceAccountId, cancellationToken))
        {
            return _accountBusy;
        }

        // Pending counts as well: that money may already be gone.
        var usedToday = await _dbContext.Transactions
            .Where(t => t.SourceAccountId == sourceAccountId &&
                t.CreatedAtUtc >= sinceUtc &&
                t.Status != TransactionStatus.Failed)
            .SumAsync(t => t.Amount.Amount, cancellationToken);

        var transaction = create(usedToday);
        if (transaction.IsFailure)
        {
            return transaction.Error;
        }

        var added = await TryAddAsync(transaction.Value, cancellationToken);
        if (added)
        {
            await databaseTransaction.CommitAsync(cancellationToken);
        }

        return new AddOutcome(transaction.Value, added);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);

    private IQueryable<Transaction> VisibleTo(Guid userId) => _dbContext.Transactions.AsNoTracking().Where(
        t => t.UserId == userId || (t.RecipientId == userId && t.Status == TransactionStatus.Completed));

    // "Read the sum, then insert" is only correct if nobody inserts in between. This named lock is held
    // until the database transaction ends, and only makes requests for the same account wait.
    private async Task<bool> TryLockAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        if (!_dbContext.Database.IsSqlServer())
        {
            return true; // unit tests on SQLite
        }

        try
        {
            await _dbContext.Database.ExecuteSqlAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {"outgoing:" + accountId}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = 5000;
                IF @result < 0
                BEGIN
                    DECLARE @message nvarchar(200) = CONCAT(
                        'Could not lock the account for the daily limit check (sp_getapplock returned ', @result, ').');
                    THROW 50001, @message, 1;
                END
                """,
                cancellationToken);
            return true;
        }
        catch (SqlException exception) when (exception.Number == LockTimeoutError)
        {
            _logger.LogWarning("Account {AccountId} is busy: {Reason}", accountId, exception.Message);
            return false; // nothing was saved, so trying again later is safe
        }
    }
}
