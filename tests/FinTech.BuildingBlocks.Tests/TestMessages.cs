using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FluentValidation;

namespace FinTech.BuildingBlocks.Tests;

/// <summary>Records what ran, so tests can assert on calls and their order.</summary>
public sealed class CallLog
{
    public List<string> Calls { get; } = [];
}

public sealed record OpenAccount(string Owner, string Currency) : ICommand<string>;

internal sealed class OpenAccountHandler(CallLog log) : ICommandHandler<OpenAccount, string>
{
    public Task<Result<string>> HandleAsync(OpenAccount request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        log.Calls.Add("handler");
        return Task.FromResult<Result<string>>($"account-of-{request.Owner}");
    }
}

internal sealed class OwnerValidator : AbstractValidator<OpenAccount>
{
    public OwnerValidator()
    {
        RuleFor(x => x.Owner).NotEmpty().WithMessage("Owner is required.");
        RuleFor(x => x.Owner).MinimumLength(3).WithMessage("Owner is too short.");
    }
}

internal sealed class CurrencyValidator : AbstractValidator<OpenAccount>
{
    public CurrencyValidator() => RuleFor(x => x.Currency).Length(3).WithMessage("Currency must have 3 letters.");
}

public sealed record CloseAccount(string Id) : ICommand;

internal sealed class CloseAccountHandler(CallLog log) : ICommandHandler<CloseAccount>
{
    public Task<Result> HandleAsync(CloseAccount request, CancellationToken cancellationToken)
    {
        log.Calls.Add("handler");
        return Task.FromResult(Result.Success());
    }
}

internal sealed class CloseAccountValidator : AbstractValidator<CloseAccount>
{
    public CloseAccountValidator() => RuleFor(x => x.Id).NotEmpty();
}

public sealed record GetBalance(string Id) : IQuery<decimal>;

internal sealed class GetBalanceHandler : IQueryHandler<GetBalance, decimal>
{
    public Task<Result<decimal>> HandleAsync(GetBalance request, CancellationToken cancellationToken) =>
        Task.FromResult<Result<decimal>>(Error.NotFound("Account.NotFound", "Account not found."));
}

public sealed record Unhandled : ICommand;
