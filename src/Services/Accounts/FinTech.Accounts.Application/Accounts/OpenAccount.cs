using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FluentValidation;

namespace FinTech.Accounts.Application.Accounts;

public sealed record OpenAccountCommand(Guid OwnerId, string Currency) : ICommand<AccountResponse>;

internal sealed class OpenAccountCommandValidator : AbstractValidator<OpenAccountCommand>
{
    public OpenAccountCommandValidator() => RuleFor(x => x.Currency)
        .Must(code => Currency.FromCode(code).IsSuccess)
        .WithMessage(MoneyErrors.UnsupportedCurrency.Message);
}

internal sealed class OpenAccountCommandHandler : ICommandHandler<OpenAccountCommand, AccountResponse>
{
    private readonly IAccountRepository _accounts;
    private readonly TimeProvider _clock;

    public OpenAccountCommandHandler(IAccountRepository accounts, TimeProvider clock)
    {
        _accounts = accounts;
        _clock = clock;
    }

    public async Task<Result<AccountResponse>> HandleAsync(
        OpenAccountCommand request, CancellationToken cancellationToken)
    {
        var existing = await _accounts.ListByOwnerAsync(request.OwnerId, cancellationToken);

        var opened = Account.Open(
            request.OwnerId, Currency.FromCode(request.Currency).Value, existing, _clock.GetUtcNow().UtcDateTime);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        _accounts.Add(opened.Value);
        var saved = await _accounts.SaveChangesAsync(cancellationToken);

        return saved.IsSuccess ? AccountResponse.From(opened.Value) : saved.Error;
    }
}
