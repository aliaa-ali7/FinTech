using FinTech.BuildingBlocks.Results;

namespace FinTech.BuildingBlocks.Domain;

/// <summary>
/// An amount in a currency. Never negative, and amounts of different currencies cannot be mixed.
/// </summary>
public sealed class Money : ValueObject
{
    // The limits of the decimal(19,4) column, so the database never rounds or overflows silently.
    public const int MaxDecimalPlaces = 4;
    public const decimal MaxAmount = 999_999_999_999_999.9999m;

    private Money(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static Money Zero(Currency currency) => new(0, currency);

    public static Result<Money> Create(decimal amount, Currency currency)
    {
        if (amount < 0)
        {
            return MoneyErrors.Negative;
        }

        if (amount > MaxAmount || decimal.Round(amount, MaxDecimalPlaces) != amount)
        {
            return MoneyErrors.OutOfRange;
        }

        return new Money(amount, currency);
    }

    public Result<Money> Add(Money other) =>
        Currency == other.Currency ? Create(Amount + other.Amount, Currency) : MoneyErrors.CurrencyMismatch;

    public Result<Money> Subtract(Money other) =>
        Currency == other.Currency ? Create(Amount - other.Amount, Currency) : MoneyErrors.CurrencyMismatch;

    public override string ToString() => $"{Amount} {Currency}";

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }
}
