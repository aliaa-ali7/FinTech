using FinTech.Accounts.Domain;
using FinTech.Accounts.Infrastructure;
using FinTech.Accounts.Infrastructure.Persistence;
using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ApplicationAssembly = FinTech.Accounts.Application.AssemblyReference;

namespace FinTech.Accounts.Tests;

/// <summary>The real dispatcher, handlers and EF Core mapping on an in-memory SQLite database.</summary>
internal sealed class AccountsTestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;

    private AccountsTestHost()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCqrs(ApplicationAssembly.Assembly);
        services.AddAccountsInfrastructure(new ConfigurationBuilder().Build());

        services.RemoveAll<IDbContextOptionsConfiguration<AccountsDbContext>>();
        services.AddDbContext<AccountsDbContext>(options => options
            .UseSqlite(_connection)
            .ReplaceService<IModelCustomizer, SqliteRowVersion>());

        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public static async Task<AccountsTestHost> StartAsync()
    {
        var host = new AccountsTestHost();
        await host._connection.OpenAsync();
        await host.InScopeAsync(async services =>
        {
            var database = services.GetRequiredService<AccountsDbContext>().Database;
            await database.EnsureCreatedAsync();
            return await database.ExecuteSqlRawAsync(SqliteRowVersion.UpdateTrigger);
        });
        return host;
    }

    /// <summary>Each call gets its own scope, like an HTTP request.</summary>
    public async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task<TResult> SendAsync<TResult>(IRequest<TResult> request)
        where TResult : Result, IFailureFactory<TResult> =>
        InScopeAsync(services => services.GetRequiredService<IDispatcher>()
            .SendAsync(request, TestContext.Current.CancellationToken));

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    /// <summary>SQLite has no rowversion type, so a default value and a trigger imitate it.</summary>
    private sealed class SqliteRowVersion(ModelCustomizerDependencies dependencies)
        : RelationalModelCustomizer(dependencies)
    {
        public const string UpdateTrigger =
            """
            CREATE TRIGGER Accounts_RowVersion AFTER UPDATE ON Accounts
            BEGIN UPDATE Accounts SET RowVersion = randomblob(8) WHERE Id = NEW.Id; END
            """;

        public override void Customize(ModelBuilder modelBuilder, DbContext context)
        {
            base.Customize(modelBuilder, context);
            modelBuilder.Entity<Account>().Property<byte[]>("RowVersion").HasDefaultValueSql("randomblob(8)");
        }
    }
}
