using FinTech.BuildingBlocks.Security;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Infrastructure.Accounts;
using FinTech.Transactions.Infrastructure.Limits;
using FinTech.Transactions.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace FinTech.Transactions.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTransactionsInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDbContext<TransactionsDbContext>(options => options.UseSqlServer(
            configuration.GetConnectionString("Database")
                ?? throw new InvalidOperationException("ConnectionStrings:Database is not configured.")));

        services.AddOptions<DailyLimitOptions>()
            .BindConfiguration(DailyLimitOptions.SectionName)
            .Validate(options => options.CoversAllCurrencies(), "DailyLimits needs a positive amount for every currency.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IDailyLimits, DailyLimits>();
        services.AddScoped<ITransactionStore, TransactionStore>();
        services.AddAccountsClient();

        return services;
    }

    /// <summary>For Development only. Elsewhere, migrations belong in the deployment.</summary>
    public static async Task MigrateTransactionsDatabaseAsync(
        this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TransactionsDbContext>().Database.MigrateAsync(cancellationToken);
    }

    private static void AddAccountsClient(this IServiceCollection services)
    {
        services.AddOptions<AccountsApiOptions>()
            .BindConfiguration(AccountsApiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<InternalApiOptions>()
            .BindConfiguration(InternalApiOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<IAccountsClient, AccountsClient>((provider, client) =>
        {
            var api = provider.GetRequiredService<IOptions<AccountsApiOptions>>().Value;
            var key = provider.GetRequiredService<IOptions<InternalApiOptions>>().Value.ApiKey;

            client.BaseAddress = new Uri(api.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(api.TimeoutSeconds);
            client.DefaultRequestHeaders.Add(InternalApiOptions.HeaderName, key);
        });
    }
}
