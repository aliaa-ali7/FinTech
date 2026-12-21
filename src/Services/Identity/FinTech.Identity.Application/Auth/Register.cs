using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Identity.Application.Abstractions;
using FluentValidation;

namespace FinTech.Identity.Application.Auth;

public sealed record RegisterCommand(string Email, string Password, string FirstName, string LastName)
    : ICommand<Guid>;

internal sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).FollowsPasswordPolicy();
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
    }
}

internal sealed class RegisterCommandHandler : ICommandHandler<RegisterCommand, Guid>
{
    private readonly IUserAccounts _users;

    public RegisterCommandHandler(IUserAccounts users) => _users = users;

    public Task<Result<Guid>> HandleAsync(RegisterCommand request, CancellationToken cancellationToken) =>
        _users.CreateAsync(request.Email, request.Password, request.FirstName, request.LastName, cancellationToken);
}
