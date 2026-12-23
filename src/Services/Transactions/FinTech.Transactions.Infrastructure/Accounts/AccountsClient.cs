using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Infrastructure.Accounts;

/// <summary>Typed HttpClient for the internal API of the Accounts service.</summary>
internal sealed class AccountsClient : IAccountsClient
{
    private const string BasePath = "internal/accounts";

    private static readonly Error _unavailable = Error.Unavailable(
        "Accounts.Unavailable", "The account service is not available right now. Please try again later.");

    private readonly HttpClient _httpClient;
    private readonly ILogger<AccountsClient> _logger;

    public AccountsClient(HttpClient httpClient, ILogger<AccountsClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<Result<AccountRef>> FindAsync(Guid accountId, CancellationToken cancellationToken) =>
        GetAccountAsync($"{BasePath}/{accountId}", cancellationToken);

    public Task<Result<AccountRef>> FindByIbanAsync(string iban, CancellationToken cancellationToken) =>
        GetAccountAsync($"{BasePath}/by-iban/{Uri.EscapeDataString(iban)}", cancellationToken);

    public async Task<Result> ExecuteAsync(Transaction transaction, CancellationToken cancellationToken)
    {
        var operationId = transaction.Id;
        var amount = transaction.Amount.Amount;
        var currency = transaction.Amount.Currency.Code;

        (string Path, object Body) call = transaction.Type switch
        {
            TransactionType.Deposit => ("credit", new
            {
                operationId, accountId = transaction.DestinationAccountId, amount, currency,
            }),
            TransactionType.Withdrawal => ("debit", new
            {
                operationId, accountId = transaction.SourceAccountId, amount, currency,
            }),
            TransactionType.Transfer => ("transfer", new
            {
                operationId, transaction.SourceAccountId, transaction.DestinationAccountId, amount, currency,
            }),
            _ => throw new InvalidOperationException($"Unknown transaction type {transaction.Type}."),
        };

        return await SendAsync(
            () => _httpClient.PostAsJsonAsync($"{BasePath}/{call.Path}", call.Body, cancellationToken),
            _ => Task.FromResult(Result.Success()),
            error => error,
            cancellationToken);
    }

    private Task<Result<AccountRef>> GetAccountAsync(string path, CancellationToken cancellationToken) =>
        SendAsync<Result<AccountRef>>(
            () => _httpClient.GetAsync(path, cancellationToken),
            async response =>
            {
                var account = (await response.Content.ReadFromJsonAsync<AccountPayload>(cancellationToken))!;
                return new AccountRef(account.Id, account.OwnerId, Currency.FromCode(account.Currency).Value);
            },
            error => error,
            cancellationToken);

    private async Task<TResult> SendAsync<TResult>(
        Func<Task<HttpResponseMessage>> send,
        Func<HttpResponseMessage, Task<TResult>> onSuccess,
        Func<Error, TResult> onError,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await send();

            return response.IsSuccessStatusCode
                ? await onSuccess(response)
                : onError(await ReadErrorAsync(response, cancellationToken));
        }
        catch (Exception exception) when (
            exception is HttpRequestException ||
            (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested)) // = timeout
        {
            _logger.LogWarning(exception, "The Accounts service did not answer");
            return onError(_unavailable);
        }
    }

    private async Task<Error> ReadErrorAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        // A server error can happen before or after the change was saved, so the outcome is unknown.
        if (response.StatusCode is >= HttpStatusCode.InternalServerError or HttpStatusCode.RequestTimeout)
        {
            _logger.LogWarning("The Accounts service answered {StatusCode}", (int)response.StatusCode);
            return _unavailable;
        }

        var problem = await ReadProblemAsync(response, cancellationToken);
        if (problem?.ErrorCode is null)
        {
            // Not a business answer: most likely a wrong API key or URL.
            _logger.LogError("The Accounts service rejected a request with {StatusCode}", (int)response.StatusCode);
            return Error.Failure("Accounts.Rejected", "The request could not be processed.");
        }

        var message = problem.Detail ?? "The request was refused.";
        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => Error.NotFound(problem.ErrorCode, message),
            HttpStatusCode.BadRequest => Error.Validation(problem.ErrorCode, message),
            _ => Error.Conflict(problem.ErrorCode, message),
        };
    }

    private static async Task<ProblemPayload?> ReadProblemAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemPayload>(cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record AccountPayload(Guid Id, Guid OwnerId, string Currency);

    private sealed record ProblemPayload(string? ErrorCode, string? Detail);
}
