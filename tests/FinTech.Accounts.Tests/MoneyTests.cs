using System.Globalization;
using FinTech.Accounts.Domain;

namespace FinTech.Accounts.Tests;

public sealed class MoneyTests
{
    [Fact]
    public void Same_amount_and_currency_are_equal()
    {
        Assert.Equal(Egp(10.5m), Egp(10.50m));
        Assert.NotEqual(Egp(10), Egp(11));
        Assert.NotEqual(Egp(10), Money.Create(10, Currency.Usd).Value);
    }

    [Fact]
    public void Decimal_arithmetic_is_exact()
    {
        // With double, 0.1 + 0.2 is 0.30000000000000004.
        Assert.Equal(Egp(0.3m), Egp(0.1m).Add(Egp(0.2m)).Value);
        Assert.Equal(Egp(0.1m), Egp(0.3m).Subtract(Egp(0.2m)).Value);
    }

    [Theory]
    [InlineData("-0.01", "Money.Negative")]
    [InlineData("1.00001", "Money.OutOfRange")]
    [InlineData("1000000000000000", "Money.OutOfRange")]
    public void Invalid_amounts_are_rejected(string amount, string expectedCode) => Assert.Equal(
        expectedCode, Money.Create(decimal.Parse(amount, CultureInfo.InvariantCulture), Currency.Egp).Error.Code);

    [Fact]
    public void Currencies_cannot_be_mixed()
    {
        var usd = Money.Create(1, Currency.Usd).Value;

        Assert.Equal(AccountErrors.CurrencyMismatch, Egp(10).Add(usd).Error);
        Assert.Equal(AccountErrors.CurrencyMismatch, Egp(10).Subtract(usd).Error);
    }

    [Fact]
    public void Results_outside_the_allowed_range_are_rejected()
    {
        Assert.Equal(AccountErrors.NegativeAmount, Egp(1).Subtract(Egp(2)).Error);
        Assert.Equal(AccountErrors.AmountOutOfRange, Egp(Money.MaxAmount).Add(Egp(1)).Error);
    }

    [Theory]
    [InlineData("EGP", true)]
    [InlineData("usd", true)]
    [InlineData("EUR", true)]
    [InlineData("GBP", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_supported_currencies_exist(string? code, bool supported) =>
        Assert.Equal(supported, Currency.FromCode(code).IsSuccess);

    private static Money Egp(decimal amount) => Money.Create(amount, Currency.Egp).Value;
}
