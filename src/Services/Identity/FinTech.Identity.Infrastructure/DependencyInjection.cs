using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Application.Auth;
using FinTech.Identity.Infrastructure.Persistence;
using FinTech.Identity.Infrastructure.Tokens;
using FinTech.Identity.Infrastructure.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinTech.Identity.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Needs JwtOptions, which AddJwtAuthentication registers.</summary>
    public static IServiceCollection AddIdentityInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<AppIdentityDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException("ConnectionStrings:Database is not configured.")));

        // "Core" = users, passwords, roles and lockout, without the cookie login of AddIdentity.
        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // The user name is the email, which allows more characters than Identity's default list.
                options.User.AllowedUserNameCharacters = string.Empty;

                options.Password.RequiredLength = PasswordPolicy.MinLength;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppIdentityDbContext>();

        services.AddOptions<AuthTokenOptions>()
            .BindConfiguration(AuthTokenOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IRefreshTokenStore, RefreshTokenStore>();

        return services;
    }
}
