using FinTech.BuildingBlocks.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.Identity.Infrastructure.Persistence;

public static class DatabaseInitializer
{
    /// <summary>
    /// Creates missing roles, and applies migrations first if asked to. Outside Development,
    /// migrations belong in the deployment: several instances starting at once must not race.
    /// </summary>
    public static async Task InitializeIdentityDatabaseAsync(
        this IServiceProvider services, bool applyMigrations, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        if (applyMigrations)
        {
            await scope.ServiceProvider.GetRequiredService<AppIdentityDbContext>().Database.MigrateAsync(cancellationToken);
        }

        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.All)
        {
            if (await roleManager.RoleExistsAsync(role))
            {
                continue;
            }

            var created = await roleManager.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() });
            if (!created.Succeeded)
            {
                throw new InvalidOperationException($"Could not create role {role}: {created}");
            }
        }
    }
}
