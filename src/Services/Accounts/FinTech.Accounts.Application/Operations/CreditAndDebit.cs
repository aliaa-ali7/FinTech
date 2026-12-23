using System.Globalization;
using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FluentValidation;

namespace FinTech.Accounts.Application.Operations;

public sealed record CreditAccountCommand(Guid OperationId, Guid AccountId, decimal Amount, string Currency)
    : IAccountOperation
{
    string IAccountOperation.Fingerprint =>
        string.Create(CultureInfo.InvariantCulture, $"credit|{AccountId}|{Amount:0.####}|{Currency}");

    IReadOnlyCollection<Guid> IAccountOperation.AccountIds => [AccountId];
}

public sealed record DebitAccountCommand(Guid OperationId, Guid AccountId, decimal Amount, string Currency)
    : IAccountOperation
{
    string IAccountOperation.Fingerprint =>
        string.Create(CultureInfo.InvariantCulture, $"debit|{AccountId}|{Amount:0.####}|{Currency}");

    IReadOnlyCollection<Guid> IAccountOperation.AccountIds => [AccountId];
}

internal sealed class CreditAccountCommandValidator : AbstractValidator<CreditAccountCommand>
{
    public CreditAccountCommandValidator()
    {
        RuleFor(x => x.OperationId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).Must(code => Currency.FromCode(code).IsSuccess);
    }
}

internal sealed class DebitAccountCommandValidator : AbstractValidator<DebitAccountCommand>
{
    public DebitAccountCommandValidator()
    {
        RuleFor(x => x.OperationId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).Must(code => Currency.FromCode(code).IsSuccess);
    }
}

internal sealed class CreditAccountCommandHandler : AccountOperationHandler<CreditAccountCommand>
{
    public CreditAccountCommandHandler(IAccountRepository accounts, TimeProvider clock)
        : base(accounts, clock)
    {
    }

    protected override async Task<Result> ApplyAsync(CreditAccountCommand request, CancellationToken cancellationToken)
    {
        var amount = Money.Create(request.Amount, Currency.FromCode(request.Currency).Value);
        if (amount.IsFailure)
        {
            return amount;
        }

        var account = await Accounts.FindAsync(request.AccountId, cancellationToken);
        return account is null ? AccountErrors.NotFound : account.Credit(amount.Value);
    }
}

internal sealed class DebitAccountCommandHandler : AccountOperationHandler<DebitAccountCommand>
{
    public DebitAccountCommandHandler(IAccountRepository accounts, TimeProvider clock)
        : base(accounts, clock)
    {
    }

    protected override async Task<Result> ApplyAsync(DebitAccountCommand request, CancellationToken cancellationToken)
    {
        var amount = Money.Create(request.Amount, Currency.FromCode(request.Currency).Value);
        if (amount.IsFailure)
        {
            return amount;
        }

        var account = await Accounts.FindAsync(request.AccountId, cancellationToken);
        return account is null ? AccountErrors.NotFound : account.Debit(amount.Value);
    }
}
