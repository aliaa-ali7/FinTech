using System.Security.Claims;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.ProblemMapping;
using FinTech.Transactions.Application.Transactions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace FinTech.Transactions.API.Endpoints;

internal static class TransactionEndpoints
{
    private const string IdempotencyKeyHeader = "Idempotency-Key";
    private const string PendingStatus = "Pending";

    public static IEndpointRouteBuilder MapTransactionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/transactions")
            .WithTags("Transactions")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/deposit", async (
                MoneyRequest request,
                [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
                ToHttpResult(await dispatcher.SendAsync(
                    new DepositCommand(user.GetUserId(), idempotencyKey!, request.AccountId, request.Amount), ct)))
            .WithSummary("Deposit cash into one of my accounts")
            .DescribeMoneyEndpoint();

        group.MapPost("/withdraw", async (
                MoneyRequest request,
                [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
                ToHttpResult(await dispatcher.SendAsync(
                    new WithdrawCommand(user.GetUserId(), idempotencyKey!, request.AccountId, request.Amount), ct)))
            .WithSummary("Withdraw cash from one of my accounts")
            .DescribeMoneyEndpoint();

        group.MapPost("/transfer", async (
                TransferRequest request,
                [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct) =>
                ToHttpResult(await dispatcher.SendAsync(
                    new TransferCommand(
                        user.GetUserId(),
                        idempotencyKey!,
                        request.SourceAccountId,
                        request.DestinationIban,
                        request.Amount),
                    ct)))
            .WithSummary("Transfer money from one of my accounts to any IBAN")
            .DescribeMoneyEndpoint();

        group.MapGet("/", async (
                Guid? accountId,
                ClaimsPrincipal user,
                IDispatcher dispatcher,
                CancellationToken ct,
                int page = 1,
                int pageSize = 20) =>
                (await dispatcher.SendAsync(
                    new GetTransactionsQuery(user.GetUserId(), accountId, page, pageSize), ct)).ToHttpResult())
            .WithSummary("My transactions, newest first (including transfers I received)")
            .Produces<PagedResponse<TransactionResponse>>()
            .ProducesValidationProblem();

        group.MapGet("/{id:guid}", async (
                Guid id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new GetTransactionQuery(id, user.GetUserId()), ct)).ToHttpResult())
            .WithSummary("Get one of my transactions")
            .Produces<TransactionResponse>();

        return app;
    }

    // 202 for Pending: we accepted the request, but do not know the outcome yet.
    private static IResult ToHttpResult(Result<TransactionResponse> result) => result.ToHttpResult(transaction =>
        transaction.Status == PendingStatus
            ? Results.Accepted($"/api/transactions/{transaction.Id}", transaction)
            : Results.Created($"/api/transactions/{transaction.Id}", transaction));

    private static void DescribeMoneyEndpoint(this RouteHandlerBuilder endpoint) => endpoint
        .Produces<TransactionResponse>(StatusCodes.Status201Created)
        .Produces<TransactionResponse>(StatusCodes.Status202Accepted)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .AddOpenApiOperationTransformer((operation, _, _) =>
        {
            foreach (var parameter in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
            {
                if (parameter.Name == IdempotencyKeyHeader)
                {
                    parameter.Required = true;
                    parameter.Description =
                        "A unique value (such as a UUID) per operation. Repeat it when you retry: the operation runs " +
                        "once, and you get the original response. Using it for a different request returns 409.";
                }
            }

            return Task.CompletedTask;
        });

    internal sealed record MoneyRequest(Guid AccountId, decimal Amount);

    internal sealed record TransferRequest(Guid SourceAccountId, string DestinationIban, decimal Amount);
}
