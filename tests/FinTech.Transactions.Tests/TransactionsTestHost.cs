using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FinTech.Transactions.Infrastructure;
using FinTech.Transactions.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ApplicationAssembly = FinTech.Transactions.Application.AssemblyReference;

namespace FinTech.Transactions.Tests;

/// <summary>
/// The real dispatcher, handlers and EF Core mapping on in-memory SQLite, with a fake Accounts service.
/// The daily limit for EGP is 1000.
/// </summary>
internal sealed class TransactionsTestHost : IAsyncDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;

    private TransactionsTestHost()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DailyLimits:OutgoingPerAccount:EGP"] = "1000",
            ["DailyLimits:OutgoingPerAccount:USD"] = "20",
            ["DailyLimits:OutgoingPerAccount:EUR"] = "20",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddLogging();
        services.AddCqrs(ApplicationAssembly.Assembly);
        services.AddTransactionsInfrastructure(configuration);

        services.RemoveAll<IAccountsClient>();
        services.AddSingleton<IAccountsClient>(Accounts);
        services.RemoveAll<IDbContextOptionsConfiguration<TransactionsDbContext>>();
        services.AddDbContext<TransactionsDbContext>(options => options.UseSqlite(_connection));

        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public TestClock Clock { get; } = new();

    public FakeAccounts Accounts { get; } = new();

    public static async Task<TransactionsTestHost> StartAsync()
    {
        var host = new TransactionsTestHost();
        await host._connection.OpenAsync();
        await host.QueryAsync(db => db.Database.EnsureCreatedAsync());
        return host;
    }

    /// <summary>Each call gets its own scope, like an HTTP request.</summary>
    public async Task<TResult> SendAsync<TResult>(IRequest<TResult> request)
        where TResult : Result, IFailureFactory<TResult>
    {
        await using var scope = _provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .SendAsync(request, TestContext.Current.CancellationToken);
    }

    public async Task<T> QueryAsync<T>(Func<TransactionsDbContext, Task<T>> query)
    {
        await using var scope = _provider.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<TransactionsDbContext>());
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class TestClock : TimeProvider
{
    private DateTimeOffset _now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

internal sealed class FakeAccounts : IAccountsClient
{
    public static readonly Error Unavailable = Error.Unavailable("Accounts.Unavailable", "No answer.");

    private readonly Dictionary<string, AccountRef> _byIban = [];

    /// <summary>The answer to the next balance changes.</summary>
    public Result NextResult { get; set; } = Result.Success();

    public bool IsDown { get; set; }

    /// <summary>Runs while a balance change is in progress.</summary>
    public Func<Task>? DuringExecute { get; set; }

    public List<Guid> Executed { get; } = [];

    public AccountRef Add(Guid owner, string iban, Currency? currency = null) =>
        _byIban[iban] = new AccountRef(Guid.NewGuid(), owner, currency ?? Currency.Egp);

    public Task<Result<AccountRef>> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        Task.FromResult(Answer(_byIban.Values.FirstOrDefault(a => a.Id == accountId)));

    public Task<Result<AccountRef>> FindByIbanAsync(string iban, CancellationToken cancellationToken) =>
        Task.FromResult(Answer(_byIban.GetValueOrDefault(iban)));

    public async Task<Result> ExecuteAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        Executed.Add(transaction.Id);
        if (DuringExecute is { } callback)
        {
            DuringExecute = null;
            await callback();
        }

        return NextResult;
    }

    private Result<AccountRef> Answer(AccountRef? account)
    {
        if (IsDown)
        {
            return Unavailable;
        }

        return account is null ? Error.NotFound("Account.NotFound", "Account not found.") : account;
    }
}
