using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Transactions;
using FinTech.Transactions.Domain;

namespace FinTech.Transactions.Tests;

/// <summary>The summary for charts and the history filters, on the real handlers and EF Core mapping.</summary>
public sealed class TransactionQueryTests
{
    private static readonly DateOnly _day1 = new(2030, 1, 1); // the test clock starts here, at noon UTC
    private static readonly DateOnly _day2 = new(2030, 1, 2);

    private static readonly Guid _alice = Guid.NewGuid();
    private static readonly Guid _bob = Guid.NewGuid();

    // ---------- summary ----------

    [Fact]
    public async Task Summary_adds_completed_money_in_and_out_per_day_and_currency()
    {
        await using var host = await TransactionsTestHost.StartAsync();
        var aliceEgp = host.Accounts.Add(_alice, "EG-ALICE");
        host.Accounts.Add(_alice, "EG-ALICE-SAVINGS");
        var aliceUsd = host.Accounts.Add(_alice, "EG-ALICE-USD", Currency.Usd);
        var bobEgp = host.Accounts.Add(_bob, "EG-BOB");

        // Day 1: deposit, withdrawal, transfer to Bob; a refused and an unconfirmed one do not count.
        await host.SendAsync(new DepositCommand(_alice, "d1", aliceEgp.Id, 100));
        await host.SendAsync(new WithdrawCommand(_alice, "w1", aliceEgp.Id, 30));
        await host.SendAsync(new TransferCommand(_alice, "t1", aliceEgp.Id, "EG-BOB", 20.5m));
        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "Too low.");
        await host.SendAsync(new WithdrawCommand(_alice, "refused", aliceEgp.Id, 5));
        host.Accounts.NextResult = FakeAccounts.Unavailable;
        await host.SendAsync(new DepositCommand(_alice, "pending", aliceEgp.Id, 7));
        host.Accounts.NextResult = Result.Success();

        // Day 2: Bob sends money back, Alice moves money between her own accounts, and a USD deposit.
        host.Clock.Advance(TimeSpan.FromDays(1));
        await host.SendAsync(new TransferCommand(_bob, "t2", bobEgp.Id, "EG-ALICE", 15));
        await host.SendAsync(new TransferCommand(_alice, "own", aliceEgp.Id, "EG-ALICE-SAVINGS", 10));
        await host.SendAsync(new DepositCommand(_alice, "usd", aliceUsd.Id, 4.25m));

        var alice = (await host.SendAsync(new GetTransactionSummaryQuery(_alice, _day1, _day2))).Value;
        var bob = (await host.SendAsync(new GetTransactionSummaryQuery(_bob, _day1, _day2))).Value;

        Assert.Equal((_day1, _day2), (alice.From, alice.To));
        Assert.Equal(
            [
                new DailyFlowResponse(_day1, "EGP", 100, 50.5m),
                new DailyFlowResponse(_day2, "EGP", 25, 10), // 15 from Bob + 10 own transfer in; 10 own transfer out
                new DailyFlowResponse(_day2, "USD", 4.25m, 0),
            ],
            alice.Days);
        Assert.Equal([new CurrencyFlowResponse("EGP", 125, 60.5m), new CurrencyFlowResponse("USD", 4.25m, 0)], alice.Totals);
        Assert.Equal(
            [new DailyFlowResponse(_day1, "EGP", 20.5m, 0), new DailyFlowResponse(_day2, "EGP", 0, 15)],
            bob.Days);
    }

    [Fact]
    public async Task Summary_includes_both_ends_of_the_period_only()
    {
        await using var host = await TransactionsTestHost.StartAsync();
        var account = host.Accounts.Add(_alice, "EG-ALICE");
        await host.SendAsync(new DepositCommand(_alice, "day1", account.Id, 1));
        host.Clock.Advance(TimeSpan.FromDays(1));
        await host.SendAsync(new DepositCommand(_alice, "day2", account.Id, 2));
        host.Clock.Advance(TimeSpan.FromDays(1));
        await host.SendAsync(new DepositCommand(_alice, "day3", account.Id, 3));

        var summary = (await host.SendAsync(new GetTransactionSummaryQuery(_alice, _day2, _day2))).Value;

        Assert.Equal(2m, Assert.Single(summary.Days).MoneyIn);
        Assert.Empty((await host.SendAsync(new GetTransactionSummaryQuery(_bob, _day1, _day2.AddDays(1)))).Value.Days);
    }

    [Fact]
    public async Task Summary_defaults_to_the_last_30_days()
    {
        await using var host = await TransactionsTestHost.StartAsync();

        var byDefault = (await host.SendAsync(new GetTransactionSummaryQuery(_alice, null, null))).Value;
        var fromOnly = (await host.SendAsync(new GetTransactionSummaryQuery(_alice, new DateOnly(2029, 6, 1), null))).Value;

        Assert.Equal((new DateOnly(2029, 12, 3), _day1), (byDefault.From, byDefault.To));
        Assert.Equal((new DateOnly(2029, 6, 1), new DateOnly(2029, 6, 30)), (fromOnly.From, fromOnly.To));
    }

    [Theory]
    [InlineData("2030-01-02", "2030-01-01", "to")]   // reversed
    [InlineData("2028-12-31", "2030-01-01", "from")] // 367 days with both ends
    public async Task Invalid_summary_period_is_a_validation_error(string from, string? to, string field)
    {
        await using var host = await TransactionsTestHost.StartAsync();

        var result = await host.SendAsync(new GetTransactionSummaryQuery(
            _alice, DateOnly.Parse(from), to is null ? null : DateOnly.Parse(to)));

        Assert.Contains(field, Assert.IsType<ValidationError>(result.Error).Errors.Keys);
    }

    // ---------- history filters ----------

    [Fact]
    public async Task History_can_be_filtered_by_type_status_and_days()
    {
        await using var host = await TransactionsTestHost.StartAsync();
        var account = await SeedHistoryAsync(host);

        Assert.Equal([5m, 30m], await AmountsAsync(host, type: "withdrawal"));
        Assert.Equal([5m], await AmountsAsync(host, status: "Failed"));
        Assert.Equal([20m], await AmountsAsync(host, from: _day2));
        Assert.Equal([5m, 30m, 100m], await AmountsAsync(host, to: _day1));
        Assert.Equal([30m], await AmountsAsync(host, type: "Withdrawal", status: "Completed", to: _day1));
        Assert.Equal(4, (await HistoryAsync(host, accountId: account)).TotalCount);
    }

    [Fact]
    public async Task History_search_matches_part_of_a_reference_or_an_exact_amount()
    {
        await using var host = await TransactionsTestHost.StartAsync();
        await SeedHistoryAsync(host);
        var deposit = (await HistoryAsync(host, type: "Deposit")).Items.Single();
        var reference = deposit.Id.ToString()[^10..]; // the end is random; the start is a shared timestamp

        Assert.Equal([100m], await AmountsAsync(host, search: reference));
        Assert.Equal([100m], await AmountsAsync(host, search: "#" + reference.ToUpperInvariant()));
        Assert.Equal([30m], await AmountsAsync(host, search: "30.00"));
        Assert.Empty(await AmountsAsync(host, search: "no-such%"));
        Assert.Empty(await AmountsAsync(host, search: "0b")); // too short to be a reference, and not an amount
    }

    [Theory]
    [InlineData("Bogus", null)]
    [InlineData("1", null)] // a number is not a type name
    [InlineData(null, "Done")]
    public async Task Unknown_type_or_status_is_a_validation_error(string? type, string? status)
    {
        await using var host = await TransactionsTestHost.StartAsync();

        var result = await host.SendAsync(new GetTransactionsQuery(_alice, null, 1, 20, type, status));

        Assert.IsType<ValidationError>(result.Error);
    }

    [Fact]
    public async Task History_period_must_not_be_reversed()
    {
        await using var host = await TransactionsTestHost.StartAsync();

        var result = await host.SendAsync(new GetTransactionsQuery(_alice, null, 1, 20, From: _day2, To: _day1));

        Assert.IsType<ValidationError>(result.Error);
    }

    /// <summary>Day 1: deposit 100, withdrawal 30, refused withdrawal 5. Day 2: transfer 20 to Bob.</summary>
    private static async Task<Guid> SeedHistoryAsync(TransactionsTestHost host)
    {
        var account = host.Accounts.Add(_alice, "EG-ALICE");
        host.Accounts.Add(_bob, "EG-BOB");
        await host.SendAsync(new DepositCommand(_alice, "d", account.Id, 100));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SendAsync(new WithdrawCommand(_alice, "w", account.Id, 30));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        host.Accounts.NextResult = Error.Conflict("Account.InsufficientFunds", "Too low.");
        await host.SendAsync(new WithdrawCommand(_alice, "refused", account.Id, 5));
        host.Accounts.NextResult = Result.Success();
        host.Clock.Advance(TimeSpan.FromDays(1));
        await host.SendAsync(new TransferCommand(_alice, "t", account.Id, "EG-BOB", 20));
        return account.Id;
    }

    private static async Task<PagedResponse<TransactionResponse>> HistoryAsync(
        TransactionsTestHost host,
        Guid? accountId = null,
        string? type = null,
        string? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? search = null) =>
        (await host.SendAsync(new GetTransactionsQuery(_alice, accountId, 1, 100, type, status, from, to, search))).Value;

    private static async Task<decimal[]> AmountsAsync(
        TransactionsTestHost host,
        string? type = null,
        string? status = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? search = null) =>
        [.. (await HistoryAsync(host, null, type, status, from, to, search)).Items.Select(t => t.Amount)];
}
