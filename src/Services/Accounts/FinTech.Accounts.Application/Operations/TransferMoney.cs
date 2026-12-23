using System.Globalization;
using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;
using FluentValidation;

namespace FinTech.Accounts.Application.Operations;

public sealed record TransferMoneyCommand(
    Guid OperationId, Guid SourceAccountId, Guid DestinationAccountId, decimal Amount, string Currency)
    : IAccountOperation
{
    string IAccountOperation.Fingerprint => string.Create(
        CultureInfo.InvariantCulture,
        $"transfer|{SourceAccountId}|{DestinationAccountId}|{Amount:0.####}|{Currency}");

    IReadOnlyCollection<Guid> IAccountOperation.AccountIds => [SourceAccountId, DestinationAccountId];
}

internal sealed class TransferMoneyCommandValidator : AbstractValidator<TransferMoneyCommand>
{
    public TransferMoneyCommandValidator()
    {
        RuleFor(x => x.OperationId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).Must(code => Currency.FromCode(code).IsSuccess);
    }
}

/// <summary>
/// Both accounts and the processed operation are saved by one SaveChanges call, which is one
/// database transaction. The money can never leave one account without reaching the other.
/// </summary>
internal sealed class TransferMoneyCommandHandler : AccountOperationHandler<TransferMoneyCommand>
{
    public TransferMoneyCommandHandler(IAccountRepository accounts, TimeProvider clock)
        : base(accounts, clock)
    {
    }

    protected override async Task<Result> ApplyAsync(TransferMoneyCommand request, CancellationToken cancellationToken)
    {
        var amount = Money.Create(request.Amount, Currency.FromCode(request.Currency).Value);
        if (amount.IsFailure)
        {
            return amount;
        }

        var source = await Accounts.FindAsync(request.SourceAccountId, cancellationToken);
        var destination = await Accounts.FindAsync(request.DestinationAccountId, cancellationToken);

        return source is null || destination is null
            ? AccountErrors.NotFound
            : MoneyTransfer.Execute(source, destination, amount.Value);
    }
}
