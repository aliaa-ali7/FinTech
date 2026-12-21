using System.ComponentModel.DataAnnotations;

namespace FinTech.BuildingBlocks.Security;

/// <summary>
/// Settings that the token issuer and all validators must agree on.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = string.Empty;

    [Required]
    public string Audience { get; init; } = string.Empty;

    /// <summary>Secret for HMAC-SHA256, which needs at least 256 bits. Comes from the environment, never from code.</summary>
    [Required]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey must have at least 32 characters.")]
    public string SigningKey { get; init; } = string.Empty;
}
