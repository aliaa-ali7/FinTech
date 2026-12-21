namespace FinTech.Accounts.Domain;

public enum AccountStatus
{
    Active = 1,

    /// <summary>Blocked by an admin: no money moves and the owner cannot close it.</summary>
    Frozen = 2,

    /// <summary>Final. A closed account is kept for history and never reopened.</summary>
    Closed = 3,
}
