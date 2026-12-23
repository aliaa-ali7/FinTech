using System.Security.Claims;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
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

        group.MapPost("/login", async (
                    LoginCommand command, IDispatcher dispatcher, HttpResponse response, CancellationToken ct) =>
                (await dispatcher.SendAsync(command, ct)).ToHttpResult(tokens => Issue(response, tokens)))
            .WithSummary("Exchange email and password for an access token; the refresh token is set as a cookie")
            .Produces<AccessTokenResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/refresh", async (HttpContext http, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var result = RefreshTokenCookie.Read(http.Request) is { } refreshToken
                    ? await dispatcher.SendAsync(new RefreshCommand(refreshToken), ct)
                    : Result.Failure<AuthTokens>(AuthErrors.InvalidRefreshToken);

                if (result.IsFailure)
                {
                    RefreshTokenCookie.Clear(http.Response);
                }

                return result.ToHttpResult(tokens => Issue(http.Response, tokens));
            })
            .WithSummary("Exchange the refresh token cookie for a new access token (each refresh token works once)")
            .Produces<AccessTokenResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        // No access token needed: it may have expired already, and holding the refresh token is proof enough.
        group.MapPost("/logout", async (HttpContext http, IDispatcher dispatcher, CancellationToken ct) =>
            {
                var refreshToken = RefreshTokenCookie.Read(http.Request);
                RefreshTokenCookie.Clear(http.Response);

                return refreshToken is null
                    ? Results.NoContent()
                    : (await dispatcher.SendAsync(new LogoutCommand(refreshToken), ct)).ToHttpResult();
            })
            .WithSummary("End the session of the refresh token cookie and remove the cookie")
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

    // The refresh token goes into the HttpOnly cookie only, never into the body that scripts can read.
    private static IResult Issue(HttpResponse response, AuthTokens tokens)
    {
        RefreshTokenCookie.Write(response, tokens);
        return Results.Ok(new AccessTokenResponse(tokens.AccessToken, tokens.AccessTokenExpiresAtUtc));
    }

    internal sealed record RegisterResponse(Guid Id);

    internal sealed record AccessTokenResponse(string AccessToken, DateTime AccessTokenExpiresAtUtc);
}
