using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Domain;

/// <summary>
/// Domain service: moving money involves two accounts, so the rule belongs to neither of them.
/// </summary>
public static class MoneyTransfer
{
    /// <summary>
    /// If this fails, the source may already be debited in memory: the caller must not save the accounts.
    /// </summary>
    public static Result Execute(Account source, Account destination, Money amount)
    {
        if (source.Id == destination.Id)
        {
            return AccountErrors.SameAccount;
        }

        var debited = source.Debit(amount);
        if (debited.IsFailure)
        {
            return debited;
        }

        // Do not tell the sender why: the state of someone else's account is private.
        return destination.Credit(amount).IsSuccess ? Result.Success() : AccountErrors.DestinationUnavailable;
    }
}
