using System.Globalization;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Application.Transactions;

public sealed record DepositCommand(Guid UserId, string IdempotencyKey, Guid AccountId, decimal Amount) : IMoneyCommand
{
    string IMoneyCommand.Fingerprint =>
        string.Create(CultureInfo.InvariantCulture, $"deposit|{AccountId}|{Amount:0.####}");
}

internal sealed class DepositCommandValidator : MoneyCommandValidator<DepositCommand>;

internal sealed class DepositCommandHandler : MoneyCommandHandler<DepositCommand>
{
    public DepositCommandHandler(
        IAccountsClient accounts,
        ITransactionStore transactions,
        TimeProvider clock,
        ILogger<DepositCommandHandler> logger)
        : base(accounts, transactions, clock, logger)
    {
    }

    protected override async Task<Result<AddOutcome>> RecordPendingAsync(
        DepositCommand request, RequestContext context, CancellationToken cancellationToken)
    {
        var account = await Accounts.FindOwnedAsync(request.AccountId, request.UserId, cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        var deposit = Transaction.Deposit(context, account.Value, request.Amount);
        if (deposit.IsFailure)
        {
            return deposit.Error;
        }

        return new AddOutcome(deposit.Value, await Transactions.TryAddAsync(deposit.Value, cancellationToken));
    }
}
