using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FinTech.Transactions.Infrastructure.Persistence;

/// <summary>Lets "dotnet ef migrations add" run without starting the API or having any secrets.</summary>
internal sealed class TransactionsDbContextFactory : IDesignTimeDbContextFactory<TransactionsDbContext>
{
    public TransactionsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<TransactionsDbContext>().UseSqlServer().Options);
}
