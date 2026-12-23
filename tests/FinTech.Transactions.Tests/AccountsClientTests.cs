using System.Net;
using System.Text;
using System.Text.Json;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FinTech.Transactions.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinTech.Transactions.Tests;

/// <summary>How answers of the Accounts service are understood. The difference between "refused" and
/// "unknown" decides whether a transaction fails or stays pending.</summary>
public sealed class AccountsClientTests
{
    private const string ApiKey = "unit-test-internal-key-with-more-than-32-characters";

    private static readonly AccountRef _account = new(Guid.NewGuid(), Guid.NewGuid(), Currency.Egp);

    [Theory]
    [InlineData(HttpStatusCode.Conflict, """{"errorCode":"Account.Frozen","detail":"Frozen."}""", ErrorType.Conflict, "Account.Frozen")]
    [InlineData(HttpStatusCode.NotFound, """{"errorCode":"Account.NotFound","detail":"No."}""", ErrorType.NotFound, "Account.NotFound")]
    [InlineData(HttpStatusCode.Unauthorized, """{"title":"Unauthorized"}""", ErrorType.Failure, "Accounts.Rejected")]
    [InlineData(HttpStatusCode.BadRequest, "not json", ErrorType.Failure, "Accounts.Rejected")]
    [InlineData(HttpStatusCode.InternalServerError, "", ErrorType.Unavailable, "Accounts.Unavailable")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", ErrorType.Unavailable, "Accounts.Unavailable")]
    public async Task Error_answers_are_mapped(HttpStatusCode status, string body, ErrorType type, string code)
    {
        var result = await ExecuteAsync(_ => Task.FromResult(Json(status, body)));

        Assert.Equal((type, code), (result.Error.Type, result.Error.Code));
    }

    [Fact]
    public async Task Timeout_and_connection_failure_mean_unknown()
    {
        var timeout = await ExecuteAsync(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException("unreachable");
        });
        var refused = await ExecuteAsync(_ => throw new HttpRequestException("connection refused"));

        Assert.Equal(ErrorType.Unavailable, timeout.Error.Type);
        Assert.Equal(ErrorType.Unavailable, refused.Error.Type);
    }

    [Fact]
    public async Task Request_carries_the_api_key_and_the_transaction_id()
    {
        var deposit = NewDeposit();
        HttpRequestMessage? sent = null;
        string? body = null;
        await using var provider = BuildProvider(async (request, ct) =>
        {
            sent = request;
            body = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        var result = await provider.GetRequiredService<IAccountsClient>()
            .ExecuteAsync(deposit, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("http://accounts/internal/accounts/credit", sent!.RequestUri!.ToString());
        Assert.Equal(ApiKey, sent.Headers.GetValues("X-Internal-Api-Key").Single());
        var json = JsonDocument.Parse(body!).RootElement;
        Assert.Equal(deposit.Id, json.GetProperty("operationId").GetGuid());
        Assert.Equal(_account.Id, json.GetProperty("accountId").GetGuid());
        Assert.Equal(12.5m, json.GetProperty("amount").GetDecimal());
    }

    [Fact]
    public async Task Account_is_read()
    {
        await using var provider = BuildProvider((_, _) => Task.FromResult(Json(
            HttpStatusCode.OK, $$"""{"id":"{{_account.Id}}","ownerId":"{{_account.OwnerId}}","currency":"EGP"}""")));

        var found = await provider.GetRequiredService<IAccountsClient>()
            .FindAsync(_account.Id, TestContext.Current.CancellationToken);

        Assert.Equal(_account, found.Value);
    }

    private static async Task<Result> ExecuteAsync(Func<CancellationToken, Task<HttpResponseMessage>> answer)
    {
        await using var provider = BuildProvider((_, ct) => answer(ct));

        return await provider.GetRequiredService<IAccountsClient>()
            .ExecuteAsync(NewDeposit(), TestContext.Current.CancellationToken);
    }

    private static Transaction NewDeposit() => Transaction.Deposit(
        new RequestContext(_account.OwnerId, "key", "hash", DateTime.UtcNow), _account, 12.5m).Value;

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private static ServiceProvider BuildProvider(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AccountsApi:BaseUrl"] = "http://accounts",
            ["AccountsApi:TimeoutSeconds"] = "1",
            ["InternalApi:ApiKey"] = ApiKey,
        }).Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddTransactionsInfrastructure(configuration);
        services.ConfigureHttpClientDefaults(client =>
            client.ConfigurePrimaryHttpMessageHandler(() => new StubHandler(answer)));
        return services.BuildServiceProvider();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) => answer(request, cancellationToken);
    }
}
