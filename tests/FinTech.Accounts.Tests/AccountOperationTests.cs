using FinTech.Accounts.Application.Accounts;
using FinTech.Accounts.Application.Operations;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Tests;

public sealed class AccountOperationTests
{
    private static readonly Guid _alice = Guid.NewGuid();
    private static readonly Guid _bob = Guid.NewGuid();

    [Fact]
    public async Task Same_operation_is_applied_once()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var account = await OpenAsync(host, _alice);
        var credit = new CreditAccountCommand(Guid.NewGuid(), account, 100, "EGP");

        Assert.True((await host.SendAsync(credit)).IsSuccess);
        Assert.True((await host.SendAsync(credit)).IsSuccess);
        Assert.True((await host.SendAsync(credit with { Amount = 100.00m })).IsSuccess);

        Assert.Equal(100, await BalanceAsync(host, account, _alice));
    }

    [Fact]
    public async Task Repeated_failure_returns_the_original_error_even_if_it_would_succeed_now()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var account = await OpenAsync(host, _alice);
        var debit = new DebitAccountCommand(Guid.NewGuid(), account, 50, "EGP");

        Assert.Equal(AccountErrors.InsufficientFunds, (await host.SendAsync(debit)).Error);
        await CreditAsync(host, account, 100);

        Assert.Equal(AccountErrors.InsufficientFunds, (await host.SendAsync(debit)).Error);
        Assert.Equal(100, await BalanceAsync(host, account, _alice));
    }

    [Fact]
    public async Task Operation_id_cannot_be_reused_for_something_else()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var account = await OpenAsync(host, _alice);
        var credit = new CreditAccountCommand(Guid.NewGuid(), account, 100, "EGP");
        await host.SendAsync(credit);

        Assert.Equal(AccountErrors.OperationIdReused, (await host.SendAsync(credit with { Amount = 200 })).Error);
        Assert.Equal(AccountErrors.OperationIdReused,
            (await host.SendAsync(new DebitAccountCommand(credit.OperationId, account, 100, "EGP"))).Error);
        Assert.Equal(100, await BalanceAsync(host, account, _alice));
    }

    [Fact]
    public async Task Transfer_moves_money_once()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var (alice, bob) = (await OpenAsync(host, _alice), await OpenAsync(host, _bob));
        await CreditAsync(host, alice, 100);
        var transfer = new TransferMoneyCommand(Guid.NewGuid(), alice, bob, 30, "EGP");

        Assert.True((await host.SendAsync(transfer)).IsSuccess);
        Assert.True((await host.SendAsync(transfer)).IsSuccess);

        Assert.Equal(70, await BalanceAsync(host, alice, _alice));
        Assert.Equal(30, await BalanceAsync(host, bob, _bob));
    }

    [Fact]
    public async Task Failed_credit_does_not_keep_the_debit()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var (alice, bob) = (await OpenAsync(host, _alice), await OpenAsync(host, _bob));
        await CreditAsync(host, alice, 100);
        await host.SendAsync(new FreezeAccountCommand(bob));

        var result = await host.SendAsync(new TransferMoneyCommand(Guid.NewGuid(), alice, bob, 30, "EGP"));

        Assert.Equal(AccountErrors.DestinationUnavailable, result.Error);
        Assert.Equal(100, await BalanceAsync(host, alice, _alice));
        Assert.Equal(0, await BalanceAsync(host, bob, _bob));
    }

    [Fact]
    public async Task Impossible_operations_are_rejected()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var account = await OpenAsync(host, _alice);
        await CreditAsync(host, account, 100);

        Assert.Equal(AccountErrors.NotFound,
            (await host.SendAsync(new CreditAccountCommand(Guid.NewGuid(), Guid.NewGuid(), 1, "EGP"))).Error);
        Assert.Equal(AccountErrors.SameAccount,
            (await host.SendAsync(new TransferMoneyCommand(Guid.NewGuid(), account, account, 1, "EGP"))).Error);
        Assert.Equal(MoneyErrors.CurrencyMismatch,
            (await host.SendAsync(new DebitAccountCommand(Guid.NewGuid(), account, 1, "USD"))).Error);
        Assert.IsType<ValidationError>(
            (await host.SendAsync(new CreditAccountCommand(Guid.Empty, account, 0, "GBP"))).Error);
        Assert.Equal(100, await BalanceAsync(host, account, _alice));
    }

    [Fact]
    public async Task Account_can_be_looked_up_by_id_and_iban()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var account = (await host.SendAsync(new OpenAccountCommand(_alice, "EGP"))).Value;

        var byId = await host.SendAsync(new LookupAccountQuery(account.Id));
        var byIban = await host.SendAsync(new LookupAccountByIbanQuery(account.Iban));

        Assert.Equal(new AccountLookupResponse(account.Id, _alice, "EGP"), byId.Value);
        Assert.Equal(byId.Value, byIban.Value);
        Assert.Equal(AccountErrors.InvalidIban, (await host.SendAsync(new LookupAccountByIbanQuery("nonsense"))).Error);
        Assert.Equal(AccountErrors.NotFound,
            (await host.SendAsync(new LookupAccountByIbanQuery(Iban.Generate().Value))).Error);
    }

    private static async Task<Guid> OpenAsync(AccountsTestHost host, Guid owner) =>
        (await host.SendAsync(new OpenAccountCommand(owner, "EGP"))).Value.Id;

    private static async Task CreditAsync(AccountsTestHost host, Guid account, decimal amount) =>
        Assert.True((await host.SendAsync(new CreditAccountCommand(Guid.NewGuid(), account, amount, "EGP"))).IsSuccess);

    private static async Task<decimal> BalanceAsync(AccountsTestHost host, Guid account, Guid owner) =>
        (await host.SendAsync(new GetAccountQuery(account, owner))).Value.Balance;
}
