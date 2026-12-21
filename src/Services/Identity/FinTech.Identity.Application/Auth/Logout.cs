using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Abstractions;
using FluentValidation;

namespace FinTech.Identity.Application.Auth;

public sealed record LogoutCommand(string RefreshToken) : ICommand;

internal sealed class LogoutCommandValidator : AbstractValidator<LogoutCommand>
{
    public LogoutCommandValidator() => RuleFor(x => x.RefreshToken).NotEmpty().MaximumLength(256);
}

/// <summary>
/// Ends the session. Always succeeds, also for unknown tokens: the caller is logged out either way.
/// </summary>
internal sealed class LogoutCommandHandler : ICommandHandler<LogoutCommand>
{
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly TimeProvider _clock;

    public LogoutCommandHandler(ITokenService tokens, IRefreshTokenStore refreshTokens, TimeProvider clock)
    {
        _tokens = tokens;
        _refreshTokens = refreshTokens;
        _clock = clock;
    }

    public async Task<Result> HandleAsync(LogoutCommand request, CancellationToken cancellationToken)
    {
        var token = await _refreshTokens.FindByHashAsync(
            _tokens.HashRefreshToken(request.RefreshToken), cancellationToken);

        if (token is not null)
        {
            await _refreshTokens.RevokeFamilyAsync(
                token.FamilyId, _clock.GetUtcNow().UtcDateTime, cancellationToken);
        }

        return Result.Success();
    }
}
