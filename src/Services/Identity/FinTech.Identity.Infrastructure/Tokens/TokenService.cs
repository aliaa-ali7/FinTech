using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FinTech.BuildingBlocks.Security;
using FinTech.Identity.Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinTech.Identity.Infrastructure.Tokens;

internal sealed class TokenService : ITokenService
{
    private const int RefreshTokenBytes = 32;

    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials;
    private readonly JwtOptions _jwt;
    private readonly AuthTokenOptions _lifetimes;
    private readonly TimeProvider _clock;

    public TokenService(IOptions<JwtOptions> jwt, IOptions<AuthTokenOptions> lifetimes, TimeProvider clock)
    {
        _jwt = jwt.Value;
        _lifetimes = lifetimes.Value;
        _clock = clock;
        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey)), SecurityAlgorithms.HmacSha256);
    }

    public AccessToken CreateAccessToken(UserAccount user)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_lifetimes.AccessTokenMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Issuer,
            Audience = _jwt.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials,
            Claims = new Dictionary<string, object>
            {
                [TokenClaims.Subject] = user.Id.ToString(),
                [TokenClaims.Email] = user.Email,
                [TokenClaims.TokenId] = Guid.CreateVersion7().ToString(),
                [TokenClaims.Roles] = user.Roles.ToArray(),
            },
        });

        return new AccessToken(token, expires);
    }

    public NewRefreshToken CreateRefreshToken()
    {
        // Opaque on purpose: it carries no data, only 256 random bits that cannot be guessed.
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RefreshTokenBytes));

        return new NewRefreshToken(value, HashRefreshToken(value), TimeSpan.FromDays(_lifetimes.RefreshTokenDays));
    }

    // Plain SHA-256 is enough here: unlike a password, the input is random and cannot be brute-forced.
    public string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
