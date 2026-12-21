namespace FinTech.Identity.Application.Abstractions;

public interface ITokenService
{
    AccessToken CreateAccessToken(UserAccount user);

    /// <summary>A random refresh token, with the hash to store and how long it lives.</summary>
    NewRefreshToken CreateRefreshToken();

    string HashRefreshToken(string refreshToken);
}

public sealed record AccessToken(string Value, DateTime ExpiresAtUtc);

public sealed record NewRefreshToken(string Value, string Hash, TimeSpan Lifetime);
