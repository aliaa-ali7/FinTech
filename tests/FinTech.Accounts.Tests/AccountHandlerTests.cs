using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Application.Accounts;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.Accounts.Tests;

public sealed class AccountHandlerTests
{
    private static readonly Guid _alice = Guid.NewGuid();
    private static readonly Guid _bob = Guid.NewGuid();

    [Fact]
    public async Task Opened_account_can_be_read_back()
    {
        await using var host = await AccountsTestHost.StartAsync();

        var opened = await host.SendAsync(new OpenAccountCommand(_alice, "egp"));
        var read = await host.SendAsync(new GetAccountQuery(opened.Value.Id, _alice));

        Assert.Equal(opened.Value, read.Value);
        Assert.Equal(("EGP", 0m, "Active"), (read.Value.Currency, read.Value.Balance, read.Value.Status));
        Assert.Equal(DateTimeKind.Utc, read.Value.CreatedAtUtc.Kind);
    }

    [Theory]
    [InlineData("GBP")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Unsupported_currency_is_a_validation_error(string? currency)
    {
        await using var host = await AccountsTestHost.StartAsync();

        var result = await host.SendAsync(new OpenAccountCommand(_alice, currency!));

        Assert.Equal(["Currency"], Assert.IsType<ValidationError>(result.Error).Errors.Keys);
    }

    [Fact]
    public async Task Second_account_in_a_currency_is_rejected_until_the_first_is_closed()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var first = await OpenAsync(host, _alice);

        Assert.Equal(
            AccountErrors.CurrencyAlreadyUsed, (await host.SendAsync(new OpenAccountCommand(_alice, "EGP"))).Error);
        Assert.True((await host.SendAsync(new OpenAccountCommand(_alice, "USD"))).IsSuccess);
        Assert.True((await host.SendAsync(new OpenAccountCommand(_bob, "EGP"))).IsSuccess);

        Assert.True((await host.SendAsync(new CloseAccountCommand(first, _alice))).IsSuccess);
        Assert.True((await host.SendAsync(new OpenAccountCommand(_alice, "EGP"))).IsSuccess);
    }

    [Fact]
    public async Task Database_stops_a_second_account_that_passed_the_domain_check()
    {
        await using var host = await AccountsTestHost.StartAsync();

        // The slow request saw no accounts; another one opens an account before it saves.
        var slow = await host.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IAccountRepository>();
            var account = Account.Open(_alice, Currency.Egp, [], DateTime.UtcNow).Value;
            await OpenAsync(host, _alice);

            repository.Add(account);
            return await repository.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        Assert.Equal(AccountErrors.CurrencyAlreadyUsed, slow.Error);
    }

    [Fact]
    public async Task Users_see_only_their_own_accounts()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var alices = await OpenAsync(host, _alice);
        await OpenAsync(host, _bob);

        var list = await host.SendAsync(new GetMyAccountsQuery(_alice));

        Assert.Equal(alices, Assert.Single(list.Value).Id);
    }

    [Fact]
    public async Task Someone_elses_account_looks_like_a_missing_one()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var alices = await OpenAsync(host, _alice);

        var foreign = await host.SendAsync(new GetAccountQuery(alices, _bob));
        var missing = await host.SendAsync(new GetAccountQuery(Guid.NewGuid(), _bob));
        var close = await host.SendAsync(new CloseAccountCommand(alices, _bob));

        Assert.Equal(AccountErrors.NotFound, foreign.Error);
        Assert.Equal(missing.Error, foreign.Error);
        Assert.Equal(AccountErrors.NotFound, close.Error);
        Assert.Equal("Active", (await host.SendAsync(new GetAccountQuery(alices, _alice))).Value.Status);
    }

    [Fact]
    public async Task Freeze_blocks_closing_until_unfrozen()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var id = await OpenAsync(host, _alice);

        Assert.True((await host.SendAsync(new FreezeAccountCommand(id))).IsSuccess);
        Assert.Equal(AccountErrors.Frozen, (await host.SendAsync(new CloseAccountCommand(id, _alice))).Error);
        Assert.True((await host.SendAsync(new UnfreezeAccountCommand(id))).IsSuccess);
        Assert.True((await host.SendAsync(new CloseAccountCommand(id, _alice))).IsSuccess);

        Assert.Equal(AccountErrors.NotFound, (await host.SendAsync(new FreezeAccountCommand(Guid.NewGuid()))).Error);
        Assert.Equal(AccountErrors.NotFound, (await host.SendAsync(new UnfreezeAccountCommand(Guid.NewGuid()))).Error);
    }

    [Fact]
    public async Task Simultaneous_change_is_a_conflict_and_does_not_lose_the_first_one()
    {
        await using var host = await AccountsTestHost.StartAsync();
        var id = await OpenAsync(host, _alice);

        // Both requests read balance 0. Without RowVersion the second save would erase the first credit.
        var second = await host.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IAccountRepository>();
            var account = await repository.FindAsync(id, TestContext.Current.CancellationToken);
            Assert.True((await CreditAsync(host, id, 100)).IsSuccess);

            Assert.True(account!.Credit(Money.Create(50, Currency.Egp).Value).IsSuccess);
            return await repository.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        Assert.Equal(AccountErrors.ConcurrencyConflict, second.Error);
        Assert.Equal(100, (await host.SendAsync(new GetAccountQuery(id, _alice))).Value.Balance);
    }

    private static async Task<Guid> OpenAsync(AccountsTestHost host, Guid owner) =>
        (await host.SendAsync(new OpenAccountCommand(owner, "EGP"))).Value.Id;

    private static Task<Result> CreditAsync(AccountsTestHost host, Guid id, decimal amount) =>
        host.InScopeAsync(async services =>
        {
            var repository = services.GetRequiredService<IAccountRepository>();
            var account = await repository.FindAsync(id, TestContext.Current.CancellationToken);
            account!.Credit(Money.Create(amount, Currency.Egp).Value);
            return await repository.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
}
