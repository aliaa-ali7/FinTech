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

    public static readonly Error SameAccount =
        Error.Validation("Account.SameAccount", "Source and destination are the same account.");

    public static readonly Error DestinationUnavailable =
        Error.Conflict("Account.DestinationUnavailable", "The destination account cannot receive this transfer.");

    public static readonly Error OperationIdReused =
        Error.Conflict("Account.OperationIdReused", "This operation id was already used for a different operation.");

    public static readonly Error InvalidIban =
        Error.Validation("Iban.Invalid", "This is not a valid Egyptian IBAN.");
}
