using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using FinTech.BuildingBlocks.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinTech.BuildingBlocks.Web.Authentication;

public static class InternalApiKeyExtensions
{
    internal const string SchemeName = "InternalApiKey";

    /// <summary>
    /// Lets endpoints require <see cref="AuthorizationPolicies.InternalService"/>. That policy accepts
    /// only the API key: a user token, even of an admin, does not work there, and the key does not
    /// work on user endpoints.
    /// </summary>
    public static WebApplicationBuilder AddInternalApiKeyAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<InternalApiOptions>()
            .BindConfiguration(InternalApiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, InternalApiKeyHandler>(SchemeName, configureOptions: null);

        return builder;
    }
}

internal sealed class InternalApiKeyHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly InternalApiOptions _internalApi;

    public InternalApiKeyHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IOptions<InternalApiOptions> internalApi)
        : base(options, logger, encoder) => _internalApi = internalApi.Value;

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var provided = Request.Headers[InternalApiOptions.HeaderName].ToString();
        if (provided.Length == 0)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        // Fixed time: a normal comparison stops at the first wrong character, which leaks how many were right.
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(_internalApi.ApiKey)))
        {
            return Task.FromResult(AuthenticateResult.Fail("Wrong internal API key."));
        }

        var identity = new ClaimsIdentity(Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
