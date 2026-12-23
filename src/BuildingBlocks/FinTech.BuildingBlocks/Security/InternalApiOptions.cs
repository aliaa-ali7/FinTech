using System.ComponentModel.DataAnnotations;

namespace FinTech.BuildingBlocks.Security;

/// <summary>Shared secret for calls between services. Both sides read it from the environment.</summary>
public sealed class InternalApiOptions
{
    public const string SectionName = "InternalApi";
    public const string HeaderName = "X-Internal-Api-Key";

    [Required]
    [MinLength(32, ErrorMessage = "InternalApi:ApiKey must have at least 32 characters.")]
    public string ApiKey { get; init; } = string.Empty;
}
