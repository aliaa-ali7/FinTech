using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Transactions;
using FinTech.Transactions.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinTech.Transactions.Tests;

public sealed class MoneyCommandTests
{
    private const string AliceIban = "EG-ALICE";
    private const string BobIban = "EG-BOB";

    private static readonly Guid _alice = Guid.NewGuid();
    private static readonly Guid _bob = Guid.NewGuid();

    // ---------- outcomes ----------

    [Fact]
    public async Task Completed_transfer_is_saved_with_a_balanced_ledger()
    {
        await using var host = await StartAsync();
        var (alice, bob) = AddAccounts(host);

        var result = await host.SendAsync(new TransferCommand(_alice, "k1", alice.Id, "eg-bob", 30));

        Assert.Equal(("Completed", "Transfer", 30m), (result.Value.Status, result.Value.Type, result.Value.Amount));
        Assert.Equal((alice.Id, bob.Id), (result.Value.SourceAccountId, result.Value.DestinationAccountId));
        var entries = await host.QueryAsync(db => db.LedgerEntries.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(2, entries.Count);
        Assert.Equal(0, entries.Sum(e => e.Amount));
    }

    [Fact]
    public async Task Refused_operation_is_saved_as_failed_with_the_reason()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "The balance is too low.");

        var result = await host.SendAsync(new WithdrawCommand(_alice, "k1", alice.Id, 30));

        Assert.Equal((ErrorType.Conflict, "Account.InsufficientFunds"), (result.Error.Type, result.Error.Code));
        var history = Assert.Single(await HistoryAsync(host, _alice));
        Assert.Equal(("Failed", "The balance is too low."), (history.Status, history.FailureReason));
        Assert.Equal(0, await host.QueryAsync(db => db.LedgerEntries.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Timeout_leaves_the_transaction_pending()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        host.Accounts.NextResult = FakeAccounts.Unavailable;

        var result = await host.SendAsync(new DepositCommand(_alice, "k1", alice.Id, 30));

        Assert.Equal("Pending", result.Value.Status);
        Assert.Equal("Pending", Assert.Single(await HistoryAsync(host, _alice)).Status);
        Assert.Equal(0, await host.QueryAsync(db => db.LedgerEntries.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Nothing_is_recorded_if_the_accounts_cannot_be_checked()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        host.Accounts.IsDown = true;

        var result = await host.SendAsync(new DepositCommand(_alice, "k1", alice.Id, 30));

        Assert.Equal(ErrorType.Unavailable, result.Error.Type);
        Assert.Empty(await HistoryAsync(host, _alice));
    }

    // ---------- ownership and rules ----------

    [Fact]
    public async Task Accounts_of_others_look_like_missing_ones()
    {
        await using var host = await StartAsync();
        var (alice, bob) = AddAccounts(host);

        Assert.Equal(TransactionErrors.AccountNotFound,
            (await host.SendAsync(new DepositCommand(_alice, "k1", bob.Id, 1))).Error);
        Assert.Equal(TransactionErrors.AccountNotFound,
            (await host.SendAsync(new WithdrawCommand(_alice, "k2", bob.Id, 1))).Error);
        Assert.Equal(TransactionErrors.AccountNotFound,
            (await host.SendAsync(new TransferCommand(_alice, "k3", bob.Id, AliceIban, 1))).Error);
        Assert.Equal(TransactionErrors.AccountNotFound,
            (await host.SendAsync(new WithdrawCommand(_alice, "k4", Guid.NewGuid(), 1))).Error);
        Assert.Equal(TransactionErrors.DestinationNotFound,
            (await host.SendAsync(new TransferCommand(_alice, "k5", alice.Id, "EG-NOBODY", 1))).Error);
        Assert.Empty(host.Accounts.Executed);
    }

    [Theory]
    [InlineData(null, 10, "Idempotency-Key")]
    [InlineData("", 10, "Idempotency-Key")]
    [InlineData("k1", 0, "Amount")]
    [InlineData("k1", -1, "Amount")]
    [InlineData("k1", 1.001, "Amount")]
    public async Task Invalid_requests_are_validation_errors(string? key, decimal amount, string expectedField)
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);

        var result = await host.SendAsync(new DepositCommand(_alice, key!, alice.Id, amount));

        Assert.Equal([expectedField], Assert.IsType<ValidationError>(result.Error).Errors.Keys);
    }

    [Fact]
    public async Task Missing_iban_is_a_validation_error()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);

        var result = await host.SendAsync(new TransferCommand(_alice, "k1", alice.Id, null!, 1));

        Assert.IsType<ValidationError>(result.Error);
    }

    [Fact]
    public async Task Daily_limit_counts_withdrawals_and_transfers_but_not_failed_ones()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);

        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "Too low.");
        await host.SendAsync(new WithdrawCommand(_alice, "failed", alice.Id, 900));
        host.Accounts.NextResult = FakeAccounts.Unavailable;
        await host.SendAsync(new WithdrawCommand(_alice, "pending", alice.Id, 300));
        host.Accounts.NextResult = Result.Success();
        await host.SendAsync(new DepositCommand(_alice, "deposit", alice.Id, 5000));
        Assert.True((await host.SendAsync(new TransferCommand(_alice, "k1", alice.Id, BobIban, 600))).IsSuccess);

        // 300 pending + 600 completed = 900 of 1000.
        Assert.Equal(TransactionErrors.DailyLimitExceeded,
            (await host.SendAsync(new WithdrawCommand(_alice, "k2", alice.Id, 100.01m))).Error);
        Assert.True((await host.SendAsync(new WithdrawCommand(_alice, "k3", alice.Id, 100))).IsSuccess);

        host.Clock.Advance(TimeSpan.FromHours(12)); // midnight UTC
        Assert.True((await host.SendAsync(new WithdrawCommand(_alice, "k4", alice.Id, 1000))).IsSuccess);
    }

    // ---------- idempotency ----------

    [Fact]
    public async Task Same_key_and_body_runs_once_and_returns_the_original_response()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        var command = new TransferCommand(_alice, "k1", alice.Id, BobIban, 30);

        var first = await host.SendAsync(command);
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        var second = await host.SendAsync(command with { DestinationIban = "eg-bob", Amount = 30.00m });

        Assert.Equal(first.Value, second.Value);
        Assert.Single(host.Accounts.Executed);
    }

    [Fact]
    public async Task Repeating_a_failed_request_returns_the_original_failure()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "Too low.");
        var command = new WithdrawCommand(_alice, "k1", alice.Id, 30);

        var first = await host.SendAsync(command);
        host.Accounts.NextResult = Result.Success();
        var second = await host.SendAsync(command);

        Assert.Equal(first.Error, second.Error);
        Assert.Single(host.Accounts.Executed);
    }

    [Fact]
    public async Task Same_key_with_a_different_body_is_a_conflict()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        await host.SendAsync(new DepositCommand(_alice, "k1", alice.Id, 30));

        Assert.Equal(TransactionErrors.IdempotencyKeyReused,
            (await host.SendAsync(new DepositCommand(_alice, "k1", alice.Id, 31))).Error);
        Assert.Equal(TransactionErrors.IdempotencyKeyReused,
            (await host.SendAsync(new WithdrawCommand(_alice, "k1", alice.Id, 30))).Error);
        Assert.Single(host.Accounts.Executed);
    }

    [Fact]
    public async Task Different_users_can_use_the_same_key()
    {
        await using var host = await StartAsync();
        var (alice, bob) = AddAccounts(host);

        Assert.True((await host.SendAsync(new DepositCommand(_alice, "k1", alice.Id, 30))).IsSuccess);
        Assert.True((await host.SendAsync(new DepositCommand(_bob, "k1", bob.Id, 40))).IsSuccess);
        Assert.Equal(2, host.Accounts.Executed.Count);
    }

    [Fact]
    public async Task Repeat_while_the_first_request_is_running_does_not_run_again()
    {
        await using var host = await StartAsync();
        var (alice, _) = AddAccounts(host);
        var command = new DepositCommand(_alice, "k1", alice.Id, 30);
        Result<TransactionResponse>? repeated = null;
        host.Accounts.DuringExecute = async () => repeated = await host.SendAsync(command);

        var first = await host.SendAsync(command);

        Assert.Equal("Completed", first.Value.Status);
        Assert.Equal((first.Value.Id, "Pending"), (repeated!.Value.Id, repeated.Value.Status));
        Assert.Single(host.Accounts.Executed);
    }

    // ---------- history ----------

    [Fact]
    public async Task History_is_paged_newest_first_and_filtered_by_account()
    {
        await using var host = await StartAsync();
        var (alice, bob) = AddAccounts(host);
        var usd = host.Accounts.Add(_alice, "EG-ALICE-USD", Currency.Usd);
        foreach (var amount in new[] { 1, 2, 3 })
        {
            await host.SendAsync(new DepositCommand(_alice, $"k{amount}", alice.Id, amount));
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        await host.SendAsync(new DepositCommand(_alice, "usd", usd.Id, 4));

        var page = (await host.SendAsync(new GetTransactionsQuery(_alice, alice.Id, 1, 2))).Value;
        var lastPage = (await host.SendAsync(new GetTransactionsQuery(_alice, alice.Id, 2, 2))).Value;

        Assert.Equal([3m, 2m], page.Items.Select(t => t.Amount));
        Assert.Equal([1m], lastPage.Items.Select(t => t.Amount));
        Assert.Equal(3, page.TotalCount);
        Assert.Equal(4, (await HistoryAsync(host, _alice)).Count);
        Assert.Equal(TransactionErrors.AccountNotFound,
            (await host.SendAsync(new GetTransactionsQuery(_alice, bob.Id, 1, 20))).Error);
        Assert.IsType<ValidationError>((await host.SendAsync(new GetTransactionsQuery(_alice, null, 0, 101))).Error);
    }

    [Fact]
    public async Task Recipient_sees_completed_transfers_only()
    {
        await using var host = await StartAsync();
        var (alice, bob) = AddAccounts(host);
        var completed = await host.SendAsync(new TransferCommand(_alice, "k1", alice.Id, BobIban, 30));
        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "Too low.");
        await host.SendAsync(new TransferCommand(_alice, "k2", alice.Id, BobIban, 40));

        Assert.Equal(completed.Value.Id, Assert.Single(await HistoryAsync(host, _bob)).Id);
        Assert.Single((await host.SendAsync(new GetTransactionsQuery(_bob, bob.Id, 1, 20))).Value.Items);
        Assert.True((await host.SendAsync(new GetTransactionQuery(completed.Value.Id, _bob))).IsSuccess);

        var failed = (await HistoryAsync(host, _alice)).Single(t => t.Status == "Failed");
        Assert.Equal(TransactionErrors.NotFound, (await host.SendAsync(new GetTransactionQuery(failed.Id, _bob))).Error);
        Assert.Equal(TransactionErrors.NotFound,
            (await host.SendAsync(new GetTransactionQuery(completed.Value.Id, Guid.NewGuid()))).Error);
    }

    private static Task<TransactionsTestHost> StartAsync() => TransactionsTestHost.StartAsync();

    private static (AccountRef Alice, AccountRef Bob) AddAccounts(TransactionsTestHost host) =>
        (host.Accounts.Add(_alice, AliceIban), host.Accounts.Add(_bob, BobIban));

    private static async Task<IReadOnlyList<TransactionResponse>> HistoryAsync(TransactionsTestHost host, Guid user) =>
        (await host.SendAsync(new GetTransactionsQuery(user, null, 1, 100))).Value.Items;
}
