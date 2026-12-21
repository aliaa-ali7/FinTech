using FinTech.Accounts.Domain;

namespace FinTech.Accounts.Application.Accounts;

public sealed record AccountResponse(
    Guid Id, string Iban, string Currency, decimal Balance, string Status, DateTime CreatedAtUtc)
{
    internal static AccountResponse From(Account account) => new(
        account.Id,
        account.Iban.Value,
        account.Currency.Code,
        account.Balance.Amount,
        account.Status.ToString(),
        account.CreatedAtUtc);
}
