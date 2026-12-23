using FinTech.Accounts.Application.Operations;
using FinTech.Accounts.Domain;
using Microsoft.EntityFrameworkCore;

namespace FinTech.Accounts.Infrastructure.Persistence;

public sealed class AccountsDbContext : DbContext
{
    public AccountsDbContext(DbContextOptions<AccountsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<ProcessedOperation> ProcessedOperations => Set<ProcessedOperation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountsDbContext).Assembly);
}
