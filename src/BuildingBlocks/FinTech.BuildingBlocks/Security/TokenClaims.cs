namespace FinTech.BuildingBlocks.Security;

/// <summary>
/// Claim names in the access token: the contract between the Identity service, which issues
/// tokens, and every service that validates them.
/// </summary>
public static class TokenClaims
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string TokenId = "jti";
    public const string Roles = "roles";
}
