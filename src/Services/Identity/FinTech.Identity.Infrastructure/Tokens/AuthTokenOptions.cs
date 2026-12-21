using System.ComponentModel.DataAnnotations;

namespace FinTech.Identity.Infrastructure.Tokens;

public sealed class AuthTokenOptions
{
    public const string SectionName = "AuthTokens";

    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; }

    [Range(1, 90)]
    public int RefreshTokenDays { get; init; }
}
