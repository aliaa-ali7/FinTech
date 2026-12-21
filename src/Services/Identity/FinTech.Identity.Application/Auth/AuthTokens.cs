using FinTech.Identity.Application.Abstractions;

namespace FinTech.Identity.Application.Auth;

/// <summary>What the client gets after login and refresh.</summary>
public sealed record AuthTokens(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc)
{
    internal static AuthTokens Create(AccessToken access, NewRefreshToken refresh, DateTime refreshExpiresAtUtc) =>
        new(access.Value, access.ExpiresAtUtc, refresh.Value, refreshExpiresAtUtc);
}
