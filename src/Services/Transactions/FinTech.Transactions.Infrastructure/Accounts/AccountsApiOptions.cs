using System.ComponentModel.DataAnnotations;

namespace FinTech.Transactions.Infrastructure.Accounts;

public sealed class AccountsApiOptions
{
    public const string SectionName = "AccountsApi";

    [Required]
    [Url]
    public string BaseUrl { get; init; } = string.Empty;

    [Range(1, 60)]
    public int TimeoutSeconds { get; init; }
}
