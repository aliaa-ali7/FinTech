using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinTech.Identity.Infrastructure.Persistence;

/// <summary>Lets "dotnet ef migrations add" run without starting the API or having any secrets.</summary>
internal sealed class AppIdentityDbContextFactory : IDesignTimeDbContextFactory<AppIdentityDbContext>
{
    public AppIdentityDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppIdentityDbContext>().UseSqlServer().Options);
}
