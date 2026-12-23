using System.Net;
using FinTech.BuildingBlocks.Web;
using FinTech.BuildingBlocks.Web.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

namespace FinTech.BuildingBlocks.Tests;

public sealed class InternalApiKeyTests
{
    private const string Key = "unit-test-internal-key-with-more-than-32-characters";

    [Theory]
    [InlineData("/internal", Key, HttpStatusCode.OK)]
    [InlineData("/internal", null, HttpStatusCode.Unauthorized)]
    [InlineData("/internal", "wrong", HttpStatusCode.Unauthorized)]
    [InlineData("/public", Key, HttpStatusCode.Unauthorized)] // the key is not a login for user endpoints
    public async Task Key_opens_internal_endpoints_only(string path, string? key, HttpStatusCode expected)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["Jwt:Issuer"] = "test-issuer";
        builder.Configuration["Jwt:Audience"] = "test-audience";
        builder.Configuration["Jwt:SigningKey"] = "unit-test-signing-key-with-more-than-32-characters";
        builder.Configuration["InternalApi:ApiKey"] = Key;
        builder.AddServiceDefaults();
        builder.AddJwtAuthentication();
        builder.AddInternalApiKeyAuthentication();

        await using var app = builder.Build();
        app.UseServiceDefaults();
        app.UseJwtAuthentication();
        app.MapGet("/internal", () => "ok").RequireAuthorization(AuthorizationPolicies.InternalService);
        app.MapGet("/public", () => "ok").RequireAuthorization();
        await app.StartAsync(TestContext.Current.CancellationToken);

        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (key is not null)
        {
            request.Headers.Add("X-Internal-Api-Key", key);
        }

        using var response = await app.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }
}
