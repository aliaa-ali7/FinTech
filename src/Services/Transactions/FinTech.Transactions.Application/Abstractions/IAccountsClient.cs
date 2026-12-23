using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Domain;

namespace FinTech.Transactions.Application.Abstractions;

/// <summary>
/// Port to the Accounts service. An error of type <see cref="ErrorType.Unavailable"/> means "no
/// answer, outcome unknown"; any other error means "refused, nothing has changed".
/// </summary>
public interface IAccountsClient
{
    Task<Result<AccountRef>> FindAsync(Guid accountId, CancellationToken cancellationToken);

    Task<Result<AccountRef>> FindByIbanAsync(string iban, CancellationToken cancellationToken);

    /// <summary>Changes the balances. The transaction id is the operation id, so repeating it is safe.</summary>
    Task<Result> ExecuteAsync(Transaction transaction, CancellationToken cancellationToken);
}

internal static class AccountsClientExtensions
{
    /// <summary>An account of someone else looks exactly like one that does not exist.</summary>
    public static async Task<Result<AccountRef>> FindOwnedAsync(
        this IAccountsClient accounts, Guid accountId, Guid userId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindAsync(accountId, cancellationToken);

        if (account.IsFailure)
        {
            return account.Error.Type == ErrorType.NotFound ? TransactionErrors.AccountNotFound : account.Error;
        }

        return account.Value.OwnerId == userId ? account : TransactionErrors.AccountNotFound;
    }
}
