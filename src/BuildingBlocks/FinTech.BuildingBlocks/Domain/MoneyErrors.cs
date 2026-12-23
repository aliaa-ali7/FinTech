using FinTech.BuildingBlocks.Results;

namespace FinTech.BuildingBlocks.Domain;

public static class MoneyErrors
{
    public static readonly Error CurrencyMismatch =
        Error.Validation("Money.CurrencyMismatch", "The amounts have different currencies.");

    public static readonly Error Negative =
        Error.Validation("Money.Negative", "An amount cannot be negative.");

    public static readonly Error Zero =
        Error.Validation("Money.Zero", "The amount must be greater than zero.");

    public static readonly Error OutOfRange =
        Error.Validation("Money.OutOfRange", $"An amount can have at most {Money.MaxDecimalPlaces} decimals and 15 digits before them.");

    public static readonly Error UnsupportedCurrency =
        Error.Validation("Currency.Unsupported", "Supported currencies are EGP, USD and EUR.");
}
