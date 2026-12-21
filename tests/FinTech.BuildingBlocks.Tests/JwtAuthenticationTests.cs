using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using FinTech.BuildingBlocks.Security;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FinTech.BuildingBlocks.Tests;

public sealed class JwtAuthenticationTests
{
    private const string Key = "unit-test-signing-key-with-more-than-32-characters";

    private static readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public async Task Valid_token_is_accepted_and_exposes_the_user_id()
    {
        await using var app = await StartAsync();

        using var response = await GetAsync(app, "/me", CreateToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(
            _userId.ToString(), await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Missing_expired_or_foreign_tokens_get_401_problem_details()
    {
        await using var app = await StartAsync();
        string?[] tokens =
        [
            null,
            "garbage",
            CreateToken(expiresIn: TimeSpan.FromMinutes(-1)),
            CreateToken(key: "a-different-signing-key-with-more-than-32-characters"),
            CreateToken(issuer: "someone-else"),
            CreateToken(audience: "something-else"),
        ];

        foreach (var token in tokens)
        {
            using var response = await GetAsync(app, "/me", token);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData(Roles.Customer, HttpStatusCode.Forbidden)]
    [InlineData(Roles.Admin, HttpStatusCode.OK)]
    public async Task Admin_policy_needs_the_admin_role(string role, HttpStatusCode expected)
    {
        await using var app = await StartAsync();

        using var response = await GetAsync(app, "/admin", CreateToken(role));

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short")]
    public async Task Service_does_not_start_with_a_weak_key(string key)
    {
        await Assert.ThrowsAsync<OptionsValidationException>(() => StartAsync(key));
    }

    private static async Task<WebApplication> StartAsync(string key = Key)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Jwt:Issuer"] = "test-issuer";
        builder.Configuration["Jwt:Audience"] = "test-audience";
        builder.Configuration["Jwt:SigningKey"] = key;
        builder.AddServiceDefaults();
        builder.AddJwtAuthentication();

        var app = builder.Build();
        app.UseServiceDefaults();
        app.UseJwtAuthentication();
        app.MapGet("/me", (ClaimsPrincipal user) => user.GetUserId()).RequireAuthorization();
        app.MapGet("/admin", () => "ok").RequireAuthorization(AuthorizationPolicies.Admin);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    private static string CreateToken(
        string role = Roles.Customer,
        TimeSpan? expiresIn = null,
        string key = Key,
        string issuer = "test-issuer",
        string audience = "test-audience")
    {
        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(5));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = expires.AddMinutes(-10),
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [TokenClaims.Subject] = _userId.ToString(),
                [TokenClaims.Roles] = new[] { role },
            },
        });
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
    }
}
