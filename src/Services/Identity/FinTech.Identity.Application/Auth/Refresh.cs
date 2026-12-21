using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Domain;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FinTech.Identity.Application.Auth;

public sealed record RefreshCommand(string RefreshToken) : ICommand<AuthTokens>;

internal sealed class RefreshCommandValidator : AbstractValidator<RefreshCommand>
{
    public RefreshCommandValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
}

internal sealed class RefreshCommandHandler : ICommandHandler<RefreshCommand, AuthTokens>
{
    private readonly IUserAccounts _users;
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly TimeProvider _clock;
    private readonly ILogger<RefreshCommandHandler> _logger;

    public RefreshCommandHandler(
        IUserAccounts users,
        ITokenService tokens,
        IRefreshTokenStore refreshTokens,
        TimeProvider clock,
        ILogger<RefreshCommandHandler> logger)
    {
        _users = users;
        _tokens = tokens;
        _refreshTokens = refreshTokens;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Result<AuthTokens>> HandleAsync(RefreshCommand request, CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var current = await _refreshTokens.FindByHashAsync(
            _tokens.HashRefreshToken(request.RefreshToken), cancellationToken);

        if (current is null)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        if (current.IsRevoked)
        {
            return await RejectReuseAsync(current, now, cancellationToken);
        }

        // Load the user again, so role changes reach the new access token.
        if (current.IsExpired(now) || await _users.FindAsync(current.UserId) is not { } user)
        {
            return AuthErrors.InvalidRefreshToken;
        }

        var refresh = _tokens.CreateRefreshToken();
        var next = current.Rotate(refresh.Hash, now, refresh.Lifetime);
        _refreshTokens.Add(next);

        if (!await _refreshTokens.TrySaveChangesAsync(cancellationToken))
        {
            // Two requests used the same token at the same moment: that is reuse as well.
            return await RejectReuseAsync(current, now, cancellationToken);
        }

        return AuthTokens.Create(_tokens.CreateAccessToken(user), refresh, next.ExpiresAtUtc);
    }

    // A used token came back, so two parties hold it and we cannot tell which one is the thief.
    // End the whole session: the real user logs in again, the thief is locked out.
    private async Task<Error> RejectReuseAsync(RefreshToken token, DateTime now, CancellationToken cancellationToken)
    {
        _logger.LogWarning(
            "Revoked refresh token used again for user {UserId}; revoking token family {FamilyId}",
            token.UserId, token.FamilyId);

        await _refreshTokens.RevokeFamilyAsync(token.FamilyId, now, cancellationToken);
        return AuthErrors.InvalidRefreshToken;
    }
}
