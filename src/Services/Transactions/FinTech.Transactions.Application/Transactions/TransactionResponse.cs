using FinTech.Transactions.Domain;

namespace FinTech.Transactions.Application.Transactions;

public sealed record TransactionResponse(
    Guid Id,
    string Type,
    string Status,
    decimal Amount,
    string Currency,
    Guid? SourceAccountId,
    Guid? DestinationAccountId,
    string? FailureReason,
    DateTime CreatedAtUtc,
    DateTime? CompletedAtUtc)
{
    internal static TransactionResponse From(Transaction transaction) => new(
        transaction.Id,
        transaction.Type.ToString(),
        transaction.Status.ToString(),
        Normalize(transaction.Amount.Amount),
        transaction.Amount.Currency.Code,
        transaction.SourceAccountId,
        transaction.DestinationAccountId,
        transaction.FailureReason,
        transaction.CreatedAtUtc,
        transaction.CompletedAtUtc);

    // The database keeps 4 decimals: without this, a repeated request would answer 1000.0000 instead of 1000.
    private static decimal Normalize(decimal value) => value / 1.000000000000000000000000000000000m;
}

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
