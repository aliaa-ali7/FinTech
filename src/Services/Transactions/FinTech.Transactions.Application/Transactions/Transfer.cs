using System.Globalization;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Application.Transactions;

public sealed record TransferCommand(
    Guid UserId, string IdempotencyKey, Guid SourceAccountId, string DestinationIban, decimal Amount) : IMoneyCommand
{
    string IMoneyCommand.Fingerprint => string.Create(
        CultureInfo.InvariantCulture,
        $"transfer|{SourceAccountId}|{CompactIban}|{Amount:0.####}");

    internal string CompactIban =>
        DestinationIban.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
}

internal sealed class TransferCommandValidator : MoneyCommandValidator<TransferCommand>
{
    public TransferCommandValidator() => RuleFor(x => x.DestinationIban).NotEmpty().MaximumLength(50);
}

internal sealed class TransferCommandHandler : MoneyCommandHandler<TransferCommand>
{
    private readonly IDailyLimits _limits;

    public TransferCommandHandler(
        IAccountsClient accounts,
        ITransactionStore transactions,
        IDailyLimits limits,
        TimeProvider clock,
        ILogger<TransferCommandHandler> logger)
        : base(accounts, transactions, clock, logger) => _limits = limits;

    protected override async Task<Result<AddOutcome>> RecordPendingAsync(
        TransferCommand request, RequestContext context, CancellationToken cancellationToken)
    {
        var source = await Accounts.FindOwnedAsync(request.SourceAccountId, request.UserId, cancellationToken);
        if (source.IsFailure)
        {
            return source.Error;
        }

        var destination = await Accounts.FindByIbanAsync(request.CompactIban, cancellationToken);
        if (destination.IsFailure)
        {
            return destination.Error.Type == ErrorType.NotFound
                ? TransactionErrors.DestinationNotFound
                : destination.Error;
        }

        var limit = _limits.For(source.Value.Currency);

        return await Transactions.TryAddOutgoingAsync(
            source.Value.Id,
            context.NowUtc.Date,
            usedToday => Transaction.Transfer(
                context, source.Value, destination.Value, request.Amount, new DailyAllowance(limit, usedToday)),
            cancellationToken);
    }
}
