using FinTech.Accounts.Domain;
using FinTech.Accounts.Domain.Events;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Tests;

public sealed class AccountTests
{
    private static readonly Guid _owner = Guid.NewGuid();

    [Fact]
    public void New_account_is_active_and_empty()
    {
        var account = Open();

        Assert.Equal(AccountStatus.Active, account.Status);
        Assert.Equal(Money.Zero(Currency.Egp), account.Balance);
        Assert.True(account.IsOwnedBy(_owner));
        Assert.False(account.IsOwnedBy(Guid.NewGuid()));
        var opened = Assert.IsType<AccountOpened>(Assert.Single(account.DomainEvents));
        Assert.Equal((account.Id, _owner, account.Iban), (opened.AccountId, opened.OwnerId, opened.Iban));
    }

    [Fact]
    public void Credit_and_debit_change_the_balance_and_raise_events()
    {
        var account = Open();

        Assert.True(account.Credit(Egp(100)).IsSuccess);
        Assert.True(account.Debit(Egp(30.25m)).IsSuccess);

        Assert.Equal(Egp(69.75m), account.Balance);
        Assert.Equal(Egp(100), account.DomainEvents.OfType<AccountCredited>().Single().NewBalance);
        var debited = account.DomainEvents.OfType<AccountDebited>().Single();
        Assert.Equal((Egp(30.25m), Egp(69.75m)), (debited.Amount, debited.NewBalance));
    }

    [Fact]
    public void Whole_balance_can_be_debited_but_not_more()
    {
        var account = Open(balance: 100);

        AssertRejected(AccountErrors.InsufficientFunds, account, a => a.Debit(Egp(100.0001m)));
        Assert.True(account.Debit(Egp(100)).IsSuccess);
        Assert.Equal(Money.Zero(Currency.Egp), account.Balance);
    }

    [Fact]
    public void Other_currency_and_zero_are_rejected()
    {
        var account = Open(balance: 100);
        var usd = Money.Create(1, Currency.Usd).Value;

        AssertRejected(MoneyErrors.CurrencyMismatch, account, a => a.Credit(usd));
        AssertRejected(MoneyErrors.CurrencyMismatch, account, a => a.Debit(usd));
        AssertRejected(MoneyErrors.Zero, account, a => a.Credit(Egp(0)));
        AssertRejected(MoneyErrors.Zero, account, a => a.Debit(Egp(0)));
    }

    [Fact]
    public void Frozen_account_allows_nothing_but_unfreeze()
    {
        var account = Open();
        Assert.True(account.Freeze().IsSuccess);
        Assert.Single(account.DomainEvents.OfType<AccountFrozen>());

        AssertRejected(AccountErrors.Frozen, account, a => a.Credit(Egp(1)));
        AssertRejected(AccountErrors.Frozen, account, a => a.Debit(Egp(1)));
        AssertRejected(AccountErrors.Frozen, account, a => a.Freeze());
        AssertRejected(AccountErrors.Frozen, account, a => a.Close());

        Assert.True(account.Unfreeze().IsSuccess);
        Assert.True(account.Credit(Egp(1)).IsSuccess);
    }

    [Fact]
    public void Closed_account_is_final()
    {
        var account = Open();
        Assert.True(account.Close().IsSuccess);
        Assert.Single(account.DomainEvents.OfType<AccountClosed>());

        AssertRejected(AccountErrors.Closed, account, a => a.Credit(Egp(1)));
        AssertRejected(AccountErrors.Closed, account, a => a.Debit(Egp(1)));
        AssertRejected(AccountErrors.Closed, account, a => a.Freeze());
        AssertRejected(AccountErrors.NotFrozen, account, a => a.Unfreeze());
        AssertRejected(AccountErrors.Closed, account, a => a.Close());
    }

    [Fact]
    public void Account_with_money_cannot_be_closed() =>
        AssertRejected(AccountErrors.BalanceNotZero, Open(balance: 0.01m), a => a.Close());

    [Fact]
    public void Active_account_cannot_be_unfrozen() =>
        AssertRejected(AccountErrors.NotFrozen, Open(), a => a.Unfreeze());

    [Fact]
    public void Owner_can_have_one_open_account_per_currency()
    {
        var egp = Open();

        Assert.Equal(AccountErrors.CurrencyAlreadyUsed, OpenWith(Currency.Egp, egp).Error);
        Assert.True(OpenWith(Currency.Usd, egp).IsSuccess);

        egp.Freeze();
        Assert.Equal(AccountErrors.CurrencyAlreadyUsed, OpenWith(Currency.Egp, egp).Error);

        egp.Unfreeze();
        egp.Close();
        Assert.True(OpenWith(Currency.Egp, egp).IsSuccess);
    }

    // A rejected call must change nothing and raise no event.
    private static void AssertRejected(Error expected, Account account, Func<Account, Result> action)
    {
        var before = (account.Balance, account.Status, account.DomainEvents.Count);

        Assert.Equal(expected, action(account).Error);
        Assert.Equal(before, (account.Balance, account.Status, account.DomainEvents.Count));
    }

    private static Result<Account> OpenWith(Currency currency, params Account[] existing) =>
        Account.Open(_owner, currency, existing, DateTime.UtcNow);

    private static Account Open(decimal balance = 0)
    {
        var account = OpenWith(Currency.Egp).Value;
        if (balance > 0)
        {
            Assert.True(account.Credit(Egp(balance)).IsSuccess);
        }

        return account;
    }

    private static Money Egp(decimal amount) => Money.Create(amount, Currency.Egp).Value;
}
