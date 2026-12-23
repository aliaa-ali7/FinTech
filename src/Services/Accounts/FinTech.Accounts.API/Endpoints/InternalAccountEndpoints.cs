using FinTech.Accounts.Application.Operations;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.ProblemMapping;

namespace FinTech.Accounts.API.Endpoints;

/// <summary>
/// For other services only: requires the internal API key, is hidden from Swagger, and must never be
/// routed by the gateway.
/// </summary>
internal static class InternalAccountEndpoints
{
    public static IEndpointRouteBuilder MapInternalAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/internal/accounts")
            .RequireAuthorization(AuthorizationPolicies.InternalService)
            .ExcludeFromDescription();

        group.MapGet("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken ct) =>
            (await dispatcher.SendAsync(new LookupAccountQuery(id), ct)).ToHttpResult());

        group.MapGet("/by-iban/{iban}", async (string iban, IDispatcher dispatcher, CancellationToken ct) =>
            (await dispatcher.SendAsync(new LookupAccountByIbanQuery(iban), ct)).ToHttpResult());

        group.MapPost("/credit", async (CreditAccountCommand command, IDispatcher dispatcher, CancellationToken ct) =>
            (await dispatcher.SendAsync(command, ct)).ToHttpResult());

        group.MapPost("/debit", async (DebitAccountCommand command, IDispatcher dispatcher, CancellationToken ct) =>
            (await dispatcher.SendAsync(command, ct)).ToHttpResult());

        group.MapPost("/transfer", async (TransferMoneyCommand command, IDispatcher dispatcher, CancellationToken ct) =>
            (await dispatcher.SendAsync(command, ct)).ToHttpResult());

        return app;
    }
}
