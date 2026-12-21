using System.Security.Claims;
using System.Text;
using FinTech.BuildingBlocks.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FinTech.BuildingBlocks.Web.Authentication;

public static class AuthenticationExtensions
{
    /// <summary>
    /// Validates access tokens issued by the Identity service, using the "Jwt" configuration
    /// section. The service does not start if a setting is missing or the key is too short.
    /// </summary>
    public static WebApplicationBuilder AddJwtAuthentication(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // Keep the claim names of the token ("sub") instead of the long legacy XML ones.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.SigningKey)),
                    ValidateIssuerSigningKey = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30), // default is 5 minutes, a lot for a 15 minute token
                    NameClaimType = TokenClaims.Subject,
                    RoleClaimType = TokenClaims.Roles,
                };
            });

        builder.Services.AddAuthorizationPolicies();

        return builder;
    }

    /// <summary>Call after UseServiceDefaults, so 401 and 403 are logged and get a ProblemDetails body.</summary>
    public static WebApplication UseJwtAuthentication(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }

    /// <summary>Id of the signed-in user. Only call it on endpoints that require authorization.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(TokenClaims.Subject), out var id)
            ? id
            : throw new InvalidOperationException("The access token has no valid 'sub' claim.");
}
