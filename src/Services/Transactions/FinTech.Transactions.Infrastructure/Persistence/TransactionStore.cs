using System.Globalization;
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
    private const int MinReferenceLength = 6;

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
        Guid userId, TransactionFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = Filter(VisibleTo(userId), filter);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(t => t.CreatedAtUtc).ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<MoneyFlow>> SummarizeAsync(
        Guid userId, DateTime fromUtc, DateTime toUtcExclusive, CancellationToken cancellationToken)
    {
        var completed = _dbContext.Transactions.AsNoTracking().Where(t =>
            t.Status == TransactionStatus.Completed && t.CreatedAtUtc >= fromUtc && t.CreatedAtUtc < toUtcExclusive);

        // Two grouped queries instead of one with "UserId = @me OR RecipientId = @me": each can seek its own
        // index, (UserId, CreatedAtUtc) and (RecipientId, CreatedAtUtc). The database returns at most one
        // row per day and currency for each, so merging them here is cheap.
        var mine = await completed
            .Where(t => t.UserId == userId)
            .GroupBy(t => new { Day = t.CreatedAtUtc.Date, t.Amount.Currency })
            .Select(g => new
            {
                g.Key.Day,
                g.Key.Currency,
                MoneyIn = g.Sum(t => t.Type == TransactionType.Deposit || t.RecipientId == userId ? t.Amount.Amount : 0m),
                MoneyOut = g.Sum(t => t.Type != TransactionType.Deposit ? t.Amount.Amount : 0m),
            })
            .ToListAsync(cancellationToken);

        var received = await completed
            .Where(t => t.RecipientId == userId && t.UserId != userId)
            .GroupBy(t => new { Day = t.CreatedAtUtc.Date, t.Amount.Currency })
            .Select(g => new { g.Key.Day, g.Key.Currency, MoneyIn = g.Sum(t => t.Amount.Amount), MoneyOut = 0m })
            .ToListAsync(cancellationToken);

        return
        [
            .. mine.Concat(received)
                .GroupBy(row => (row.Day, row.Currency))
                .Select(g => new MoneyFlow(
                    DateOnly.FromDateTime(g.Key.Day), g.Key.Currency, g.Sum(r => r.MoneyIn), g.Sum(r => r.MoneyOut)))
                .OrderBy(flow => flow.Date)
                .ThenBy(flow => flow.Currency.Code, StringComparer.Ordinal),
        ];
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

    private static IQueryable<Transaction> Filter(IQueryable<Transaction> query, TransactionFilter filter)
    {
        if (filter.AccountId is { } accountId)
        {
            query = query.Where(t => t.SourceAccountId == accountId || t.DestinationAccountId == accountId);
        }

        if (filter.Type is { } type)
        {
            query = query.Where(t => t.Type == type);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (filter.FromUtc is { } fromUtc)
        {
            query = query.Where(t => t.CreatedAtUtc >= fromUtc);
        }

        if (filter.ToUtcExclusive is { } toUtc)
        {
            query = query.Where(t => t.CreatedAtUtc < toUtc);
        }

        if (filter.Search is { } search)
        {
            query = Search(query, search);
        }

        return query;
    }

    // A reference is part of the transaction id: the UI shows its last 10 characters, because the start of a
    // Version 7 GUID is a timestamp shared by everything created in the same minute. At least 6 characters,
    // only hex digits and dashes, so the user cannot send LIKE wildcards. A number also matches the exact amount.
    private static IQueryable<Transaction> Search(IQueryable<Transaction> query, string search)
    {
        var reference = search.TrimStart('#').Replace(" ", string.Empty, StringComparison.Ordinal);
        var isReference = reference.Length >= MinReferenceLength &&
            reference.All(c => char.IsAsciiHexDigit(c) || c == '-');
        var isAmount = decimal.TryParse(
            search, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount);

        if (isReference && isAmount)
        {
            var pattern = "%" + reference + "%";
            return query.Where(t => EF.Functions.Like(t.Id.ToString(), pattern) || t.Amount.Amount == amount);
        }

        if (isReference)
        {
            var pattern = "%" + reference + "%";
            return query.Where(t => EF.Functions.Like(t.Id.ToString(), pattern));
        }

        return isAmount ? query.Where(t => t.Amount.Amount == amount) : query.Where(_ => false);
    }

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
