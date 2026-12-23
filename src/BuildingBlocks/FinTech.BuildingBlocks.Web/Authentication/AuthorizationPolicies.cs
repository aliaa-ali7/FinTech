using FinTech.BuildingBlocks.Security;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.BuildingBlocks.Web.Authentication;

/// <summary>
/// All authorization policies. Endpoints ask for a policy, not a role, so a rule can change here
/// without touching the endpoints: <c>RequireAuthorization(AuthorizationPolicies.Admin)</c>.
/// </summary>
public static class AuthorizationPolicies
{
    public const string Customer = nameof(Customer);
    public const string Admin = nameof(Admin);

    /// <summary>Calls from our own services; needs AddInternalApiKeyAuthentication.</summary>
    public const string InternalService = nameof(InternalService);

    internal static IServiceCollection AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(Customer, policy => policy.RequireRole(Roles.Customer))
            .AddPolicy(Admin, policy => policy.RequireRole(Roles.Admin))
            .AddPolicy(InternalService, policy => policy
                .AddAuthenticationSchemes(InternalApiKeyExtensions.SchemeName)
                .RequireAuthenticatedUser());

        return services;
    }
}
