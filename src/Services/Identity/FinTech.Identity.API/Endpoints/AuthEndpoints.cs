using System.Security.Claims;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Web.Authentication;
using FinTech.BuildingBlocks.Web.ProblemMapping;
using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Application.Auth;

namespace FinTech.Identity.API.Endpoints;

internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .ProducesValidationProblem()
            .AddEndpointFilter(async (context, next) =>
            {
                // Responses contain tokens or personal data: no browser or proxy may cache them.
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            });

        group.MapPost("/register", async (RegisterCommand command, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(command, ct))
                    .ToHttpResult(id => Results.Created("/api/auth/me", new RegisterResponse(id))))
            .WithSummary("Create a customer account")
            .Produces<RegisterResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", async (LoginCommand command, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(command, ct)).ToHttpResult())
            .WithSummary("Exchange email and password for tokens")
            .Produces<AuthTokens>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/refresh", async (RefreshCommand command, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(command, ct)).ToHttpResult())
            .WithSummary("Exchange a refresh token for new tokens (each refresh token works once)")
            .Produces<AuthTokens>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // No access token needed: it may have expired already, and holding the refresh token is proof enough.
        group.MapPost("/logout", async (LogoutCommand command, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(command, ct)).ToHttpResult())
            .WithSummary("End the session of a refresh token")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", async (ClaimsPrincipal user, IDispatcher dispatcher, CancellationToken ct) =>
                (await dispatcher.SendAsync(new GetCurrentUserQuery(user.GetUserId()), ct)).ToHttpResult())
            .RequireAuthorization()
            .WithSummary("Profile of the signed-in user")
            .Produces<UserAccount>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    internal sealed record RegisterResponse(Guid Id);
}
