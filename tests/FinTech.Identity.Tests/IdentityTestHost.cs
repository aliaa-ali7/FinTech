using FinTech.BuildingBlocks.Application;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.BuildingBlocks.Security;
using FinTech.Identity.Application.Auth;
using FinTech.Identity.Infrastructure;
using FinTech.Identity.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ApplicationAssembly = FinTech.Identity.Application.AssemblyReference;

namespace FinTech.Identity.Tests;

/// <summary>
/// The real service registrations (dispatcher, validators, ASP.NET Core Identity, EF Core) on an
/// in-memory SQLite database, with a clock the test controls.
/// </summary>
internal sealed class IdentityTestHost : IAsyncDisposable
{
    public const string Email = "alice@example.com";
    public const string Password = "Passw0rd!";
    public const string SigningKey = "unit-test-signing-key-with-more-than-32-characters";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;

    private IdentityTestHost()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-audience",
            ["Jwt:SigningKey"] = SigningKey,
            ["AuthTokens:AccessTokenMinutes"] = "15",
            ["AuthTokens:RefreshTokenDays"] = "7",
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddLogging();
        services.AddCqrs(ApplicationAssembly.Assembly);
        services.AddIdentityInfrastructure(configuration);
        services.AddOptions<JwtOptions>().BindConfiguration(JwtOptions.SectionName);

        services.RemoveAll<IDbContextOptionsConfiguration<AppIdentityDbContext>>();
        services.AddDbContext<AppIdentityDbContext>(options => options.UseSqlite(_connection));

        _provider = services.BuildServiceProvider(validateScopes: true);
    }

    public TestClock Clock { get; } = new();

    public static async Task<IdentityTestHost> StartAsync()
    {
        var host = new IdentityTestHost();
        await host._connection.OpenAsync();
        await host.InScopeAsync(services =>
            services.GetRequiredService<AppIdentityDbContext>().Database.EnsureCreatedAsync());
        await host._provider.InitializeIdentityDatabaseAsync(applyMigrations: false);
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

    public Task<Result<Guid>> RegisterAsync(string email = Email) =>
        SendAsync(new RegisterCommand(email, Password, "Alice", "Smith"));

    public async Task<AuthTokens> RegisterAndLoginAsync()
    {
        Assert.True((await RegisterAsync()).IsSuccess);
        return (await SendAsync(new LoginCommand(Email, Password))).Value;
    }

    public async ValueTask DisposeAsync()
    {
        await _provider.DisposeAsync();
        await _connection.DisposeAsync();
    }
}

internal sealed class TestClock : TimeProvider
{
    // Whole seconds, because that is the precision of a JWT.
    private DateTimeOffset _now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
