using System.Globalization;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Application.Transactions;

public sealed record WithdrawCommand(Guid UserId, string IdempotencyKey, Guid AccountId, decimal Amount) : IMoneyCommand
{
    string IMoneyCommand.Fingerprint =>
        string.Create(CultureInfo.InvariantCulture, $"withdraw|{AccountId}|{Amount:0.####}");
}

internal sealed class WithdrawCommandValidator : MoneyCommandValidator<WithdrawCommand>;

internal sealed class WithdrawCommandHandler : MoneyCommandHandler<WithdrawCommand>
{
    private readonly IDailyLimits _limits;

    public WithdrawCommandHandler(
        IAccountsClient accounts,
        ITransactionStore transactions,
        IDailyLimits limits,
        TimeProvider clock,
        ILogger<WithdrawCommandHandler> logger)
        : base(accounts, transactions, clock, logger) => _limits = limits;

    protected override async Task<Result<AddOutcome>> RecordPendingAsync(
        WithdrawCommand request, RequestContext context, CancellationToken cancellationToken)
    {
        var account = await Accounts.FindOwnedAsync(request.AccountId, request.UserId, cancellationToken);
        if (account.IsFailure)
        {
            return account.Error;
        }

        var limit = _limits.For(account.Value.Currency);

        return await Transactions.TryAddOutgoingAsync(
            account.Value.Id,
            context.NowUtc.Date,
            usedToday => Transaction.Withdraw(
                context, account.Value, request.Amount, new DailyAllowance(limit, usedToday)),
            cancellationToken);
    }
}
