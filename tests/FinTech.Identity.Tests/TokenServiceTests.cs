using System.Text;
using FinTech.Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinTech.Identity.Tests;

public sealed class TokenServiceTests
{
    private static readonly UserAccount _user = new(
        Guid.NewGuid(), "alice@example.com", "Alice", "Smith", DateTime.UtcNow, ["Customer", "Admin"]);

    [Fact]
    public async Task Access_token_has_the_expected_claims_and_lifetime()
    {
        await using var host = await IdentityTestHost.StartAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        var token = await WithTokensAsync(host, tokens => tokens.CreateAccessToken(_user));
        var jwt = new JsonWebToken(token.Value);

        Assert.Equal(_user.Id.ToString(), jwt.Subject);
        Assert.Equal(_user.Email, jwt.GetClaim("email").Value);
        Assert.Equal(["Customer", "Admin"], jwt.Claims.Where(c => c.Type == "roles").Select(c => c.Value));
        Assert.True(Guid.TryParse(jwt.Id, out _));
        Assert.Equal("HS256", jwt.Alg);
        Assert.Equal(now, jwt.IssuedAt);
        Assert.Equal(now.AddMinutes(15), jwt.ValidTo);
        Assert.Equal(jwt.ValidTo, token.ExpiresAtUtc);
    }

    [Fact]
    public async Task Every_access_token_has_its_own_id()
    {
        await using var host = await IdentityTestHost.StartAsync();

        var first = await WithTokensAsync(host, tokens => tokens.CreateAccessToken(_user));
        var second = await WithTokensAsync(host, tokens => tokens.CreateAccessToken(_user));

        Assert.NotEqual(new JsonWebToken(first.Value).Id, new JsonWebToken(second.Value).Id);
    }

    [Theory]
    [InlineData(IdentityTestHost.SigningKey, true)]
    [InlineData("a-different-signing-key-with-more-than-32-characters", false)]
    public async Task Signature_is_valid_only_with_the_signing_key(string key, bool expected)
    {
        await using var host = await IdentityTestHost.StartAsync();
        var token = await WithTokensAsync(host, tokens => tokens.CreateAccessToken(_user));

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(token.Value, new TokenValidationParameters
        {
            ValidIssuer = "test-issuer",
            ValidAudience = "test-audience",
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
        });

        Assert.Equal(expected, validation.IsValid);
    }

    [Fact]
    public async Task Refresh_tokens_are_random_and_hashed_with_sha256()
    {
        await using var host = await IdentityTestHost.StartAsync();

        var first = await WithTokensAsync(host, tokens => tokens.CreateRefreshToken());
        var second = await WithTokensAsync(host, tokens => tokens.CreateRefreshToken());

        Assert.NotEqual(first.Value, second.Value);
        Assert.Equal(43, first.Value.Length); // 32 bytes in Base64Url
        Assert.Equal(TimeSpan.FromDays(7), first.Lifetime);
        Assert.Equal(
            "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", // published SHA-256 of "abc"
            await WithTokensAsync(host, tokens => tokens.HashRefreshToken("abc")));
    }

    private static Task<T> WithTokensAsync<T>(IdentityTestHost host, Func<ITokenService, T> action) =>
        host.InScopeAsync(services => Task.FromResult(action(services.GetRequiredService<ITokenService>())));
}
