using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Domain;

namespace FinTech.Transactions.Tests;

public sealed class TransactionTests
{
    private static readonly DateTime _now = new(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly RequestContext _request = new(Guid.NewGuid(), "key", "hash", _now);
    private static readonly DailyAllowance _plenty = new(Limit: 1000, UsedToday: 0);
    private static readonly AccountRef _source = new(Guid.NewGuid(), _request.UserId, Currency.Egp);
    private static readonly AccountRef _destination = new(Guid.NewGuid(), Guid.NewGuid(), Currency.Egp);

    [Fact]
    public void New_transaction_is_pending_and_books_nothing()
    {
        var transfer = Transaction.Transfer(_request, _source, _destination, 10, _plenty).Value;

        Assert.Equal(TransactionStatus.Pending, transfer.Status);
        Assert.Equal((_source.Id, _destination.Id), (transfer.SourceAccountId, transfer.DestinationAccountId));
        Assert.Equal(_destination.OwnerId, transfer.RecipientId);
        Assert.Null(transfer.CompletedAtUtc);
        Assert.Empty(transfer.LedgerEntries);
    }

    [Theory]
    [InlineData(0, "Money.Zero")]
    [InlineData(-5, "Money.Negative")]
    public void Amount_must_be_positive(decimal amount, string expectedCode)
    {
        Assert.Equal(expectedCode, Transaction.Deposit(_request, _source, amount).Error.Code);
        Assert.Equal(expectedCode, Transaction.Withdraw(_request, _source, amount, _plenty).Error.Code);
        Assert.Equal(expectedCode, Transaction.Transfer(_request, _source, _destination, amount, _plenty).Error.Code);
    }

    [Fact]
    public void Transfer_needs_two_accounts_in_one_currency()
    {
        var usd = _destination with { Currency = Currency.Usd };

        Assert.Equal(TransactionErrors.SameAccount, Transaction.Transfer(_request, _source, _source, 1, _plenty).Error);
        Assert.Equal(MoneyErrors.CurrencyMismatch, Transaction.Transfer(_request, _source, usd, 1, _plenty).Error);
    }

    [Theory]
    [InlineData(400, true)] // exactly the limit
    [InlineData(400.01, false)]
    public void Daily_limit_includes_what_was_used_today(decimal amount, bool allowed)
    {
        var allowance = new DailyAllowance(Limit: 1000, UsedToday: 600);

        Assert.Equal(allowed, Transaction.Withdraw(_request, _source, amount, allowance).IsSuccess);
        Assert.Equal(allowed, Transaction.Transfer(_request, _source, _destination, amount, allowance).IsSuccess);
    }

    [Fact]
    public void Completed_transactions_book_two_entries_that_sum_to_zero()
    {
        var cash = LedgerEntry.ExternalCashAccountId;

        AssertBooked(Transaction.Deposit(_request, _source, 12.34m), from: cash, to: _source.Id);
        AssertBooked(Transaction.Withdraw(_request, _source, 12.34m, _plenty), from: _source.Id, to: cash);
        AssertBooked(
            Transaction.Transfer(_request, _source, _destination, 12.34m, _plenty), _source.Id, _destination.Id);
    }

    [Fact]
    public void Failed_transaction_has_a_reason_and_books_nothing()
    {
        var deposit = Transaction.Deposit(_request, _source, 10).Value;

        deposit.Fail(Error.Conflict("Account.Frozen", "The account is frozen."));

        Assert.Equal(TransactionStatus.Failed, deposit.Status);
        Assert.Equal(("Account.Frozen", "The account is frozen."), (deposit.FailureCode, deposit.FailureReason));
        Assert.Null(deposit.CompletedAtUtc);
        Assert.Empty(deposit.LedgerEntries);
    }

    [Fact]
    public void Completed_and_failed_are_final()
    {
        var completed = Transaction.Deposit(_request, _source, 10).Value;
        completed.Complete(_now);
        var failed = Transaction.Deposit(_request, _source, 10).Value;
        failed.Fail(TransactionErrors.NotFound);

        Assert.Throws<InvalidOperationException>(() => completed.Complete(_now));
        Assert.Throws<InvalidOperationException>(() => completed.Fail(TransactionErrors.NotFound));
        Assert.Throws<InvalidOperationException>(() => failed.Complete(_now));
        Assert.Equal(2, completed.LedgerEntries.Count);
    }

    private static void AssertBooked(Result<Transaction> created, Guid from, Guid to)
    {
        var transaction = created.Value;
        transaction.Complete(_now);

        Assert.Equal(TransactionStatus.Completed, transaction.Status);
        Assert.Equal(_now, transaction.CompletedAtUtc);
        Assert.Equal(2, transaction.LedgerEntries.Count);
        Assert.Equal(0, transaction.LedgerEntries.Sum(e => e.Amount));
        Assert.Equal(-12.34m, transaction.LedgerEntries.Single(e => e.AccountId == from).Amount);
        Assert.Equal(12.34m, transaction.LedgerEntries.Single(e => e.AccountId == to).Amount);
    }
}
