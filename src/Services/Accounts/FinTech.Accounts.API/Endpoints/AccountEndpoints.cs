using System.Security.Claims;
using FinTech.Accounts.Application.Accounts;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.ProblemMapping;

namespace FinTech.Accounts.API.Endpoints;

internal static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        // The user id always comes from the token, never from the request.
        var group = app.MapGroup("/api/accounts")
            .WithTags("Accounts")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/", async (
                OpenAccountRequest request, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new OpenAccountCommand(user.GetUserId(), request.Currency), ct))
                    .ToHttpResult(account => Results.Created($"/api/accounts/{account.Id}", account)))
            .WithSummary("Open an account (EGP, USD or EUR; one open account per currency)")
            .Produces<AccountResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapGet("/", async (ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new GetMyAccountsQuery(user.GetUserId()), ct)).ToHttpResult())
            .WithSummary("List my accounts")
            .Produces<IReadOnlyList<AccountResponse>>();

        group.MapGet("/{id:guid}", async (
                Guid id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new GetAccountQuery(id, user.GetUserId()), ct)).ToHttpResult())
            .WithSummary("Get one of my accounts")
            .Produces<AccountResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/close", async (
                Guid id, ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new CloseAccountCommand(id, user.GetUserId()), ct)).ToHttpResult())
            .WithSummary("Close one of my accounts (the balance must be zero)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        var admin = group.MapGroup("/{id:guid}")
            .RequireAuthorization(AuthorizationPolicies.Admin)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapPost("/freeze", async (Guid id, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new FreezeAccountCommand(id), ct)).ToHttpResult())
            .WithSummary("Freeze any account (admin)")
            .Produces(StatusCodes.Status204NoContent);

        admin.MapPost("/unfreeze", async (Guid id, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new UnfreezeAccountCommand(id), ct)).ToHttpResult())
            .WithSummary("Unfreeze any account (admin)")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }

    internal sealed record OpenAccountRequest(string Currency);
}
