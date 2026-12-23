using FinTech.BuildingBlocks.Results;

namespace FinTech.Transactions.Domain;

public static class TransactionErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Transaction.NotFound", "Transaction not found.");

    // Also used for accounts that belong to someone else.
    public static readonly Error AccountNotFound =
        Error.NotFound("Transaction.AccountNotFound", "Account not found.");

    public static readonly Error DestinationNotFound =
        Error.NotFound("Transaction.DestinationNotFound", "There is no account with this IBAN.");

    public static readonly Error SameAccount =
        Error.Validation("Transaction.SameAccount", "Source and destination are the same account.");

    public static readonly Error DailyLimitExceeded =
        Error.Conflict("Transaction.DailyLimitExceeded", "This would exceed the daily outgoing limit of the account.");

    public static readonly Error IdempotencyKeyReused =
        Error.Conflict("Idempotency.KeyReused", "This Idempotency-Key was already used for a different request.");
}
