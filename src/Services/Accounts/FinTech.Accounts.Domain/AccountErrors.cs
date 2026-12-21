using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Domain;

public static class AccountErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Account.NotFound", "Account not found.");

    public static readonly Error CurrencyAlreadyUsed =
        Error.Conflict("Account.CurrencyAlreadyUsed", "You already have an open account in this currency.");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("Account.ConcurrencyConflict", "The account was changed by another request. Please try again.");

    public static readonly Error Frozen =
        Error.Conflict("Account.Frozen", "The account is frozen.");

    public static readonly Error NotFrozen =
        Error.Conflict("Account.NotFrozen", "The account is not frozen.");

    public static readonly Error Closed =
        Error.Conflict("Account.Closed", "The account is closed.");

    public static readonly Error BalanceNotZero =
        Error.Conflict("Account.BalanceNotZero", "Only an account with a zero balance can be closed.");

    public static readonly Error InsufficientFunds =
        Error.Conflict("Account.InsufficientFunds", "The balance is too low for this debit.");

    public static readonly Error CurrencyMismatch =
        Error.Validation("Money.CurrencyMismatch", "The amounts have different currencies.");

    public static readonly Error NegativeAmount =
        Error.Validation("Money.Negative", "An amount cannot be negative.");

    public static readonly Error ZeroAmount =
        Error.Validation("Money.Zero", "The amount must be greater than zero.");

    public static readonly Error AmountOutOfRange =
        Error.Validation("Money.OutOfRange", $"An amount can have at most {Money.MaxDecimalPlaces} decimals and 15 digits before them.");

    public static readonly Error UnsupportedCurrency =
        Error.Validation("Currency.Unsupported", "Supported currencies are EGP, USD and EUR.");

    public static readonly Error InvalidIban =
        Error.Validation("Iban.Invalid", "This is not a valid Egyptian IBAN.");
}
