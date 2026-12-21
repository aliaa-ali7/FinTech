using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Abstractions;
using FinTech.Identity.Domain;
using FluentValidation;

namespace FinTech.Identity.Application.Auth;

public sealed record LoginCommand(string Email, string Password) : ICommand<AuthTokens>;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        // No password policy here: it would tell an attacker which guesses are pointless.
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(PasswordPolicy.MaxLength);
    }
}

internal sealed class LoginCommandHandler : ICommandHandler<LoginCommand, AuthTokens>
{
    private readonly IUserAccounts _users;
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenStore _refreshTokens;
    private readonly TimeProvider _clock;

    public LoginCommandHandler(
        IUserAccounts users, ITokenService tokens, IRefreshTokenStore refreshTokens, TimeProvider clock)
    {
        _users = users;
        _tokens = tokens;
        _refreshTokens = refreshTokens;
        _clock = clock;
    }

    public async Task<Result<AuthTokens>> HandleAsync(LoginCommand request, CancellationToken cancellationToken)
    {
        var credentials = await _users.CheckCredentialsAsync(request.Email, request.Password);
        if (credentials.IsFailure)
        {
            return credentials.Error;
        }

        var user = credentials.Value;
        var refresh = _tokens.CreateRefreshToken();
        var stored = RefreshToken.StartFamily(
            user.Id, refresh.Hash, _clock.GetUtcNow().UtcDateTime, refresh.Lifetime);

        _refreshTokens.Add(stored);
        await _refreshTokens.TrySaveChangesAsync(cancellationToken); // only inserts, so it cannot conflict

        return AuthTokens.Create(_tokens.CreateAccessToken(user), refresh, stored.ExpiresAtUtc);
    }
}
