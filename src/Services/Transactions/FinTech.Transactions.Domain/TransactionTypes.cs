using FinTech.BuildingBlocks.Domain;

namespace FinTech.Transactions.Domain;

public enum TransactionType
{
    Deposit = 1,
    Withdrawal = 2,
    Transfer = 3,
}

public enum TransactionStatus
{
    /// <summary>Recorded, but the outcome is not known (yet).</summary>
    Pending = 1,
    Completed = 2,
    Failed = 3,
}

/// <summary>What this service needs to know about an account; the Accounts service owns the rest.</summary>
public sealed record AccountRef(Guid Id, Guid OwnerId, Currency Currency);

/// <summary>Who asked, when, and how to recognize the same request if it is sent again.</summary>
public sealed record RequestContext(Guid UserId, string IdempotencyKey, string RequestHash, DateTime NowUtc);

/// <summary>How much may leave an account per day, and how much already did.</summary>
public sealed record DailyAllowance(decimal Limit, decimal UsedToday)
{
    public bool Allows(Money amount) => UsedToday + amount.Amount <= Limit;
}
