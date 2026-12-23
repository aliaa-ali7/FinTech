using System.Security.Cryptography;
using System.Text;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FluentValidation;
using Microsoft.Extensions.Logging;

namespace FinTech.Transactions.Application.Transactions;

/// <summary>A request that moves money: deposit, withdrawal or transfer.</summary>
public interface IMoneyCommand : ICommand<TransactionResponse>
{
    Guid UserId { get; }

    string IdempotencyKey { get; }

    decimal Amount { get; }

    /// <summary>Everything that makes two requests "the same request".</summary>
    string Fingerprint { get; }
}

internal abstract class MoneyCommandValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : IMoneyCommand
{
    protected MoneyCommandValidator()
    {
        RuleFor(x => x.IdempotencyKey).NotEmpty().MaximumLength(100)
            .OverridePropertyName("Idempotency-Key").WithName("Idempotency-Key");
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(15, 2, ignoreTrailingZeros: true);
    }
}

/// <summary>
/// The flow shared by all money movements:
/// answer repeated requests → record as Pending → call Accounts → record the outcome.
/// </summary>
internal abstract class MoneyCommandHandler<TCommand> : ICommandHandler<TCommand, TransactionResponse>
    where TCommand : IMoneyCommand
{
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;

    protected MoneyCommandHandler(
        IAccountsClient accounts, ITransactionStore transactions, TimeProvider clock, ILogger logger)
    {
        Accounts = accounts;
        Transactions = transactions;
        _clock = clock;
        _logger = logger;
    }

    protected IAccountsClient Accounts { get; }

    protected ITransactionStore Transactions { get; }

    public async Task<Result<TransactionResponse>> HandleAsync(TCommand request, CancellationToken cancellationToken)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Fingerprint)));

        if (await FindOriginalAsync(request, cancellationToken) is { } original)
        {
            return Replay(original, hash);
        }

        var context = new RequestContext(
            request.UserId, request.IdempotencyKey, hash, _clock.GetUtcNow().UtcDateTime);

        var recorded = await RecordPendingAsync(request, context, cancellationToken);
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        if (!recorded.Value.Added)
        {
            // The same request arrived twice at the same moment, and the other one was faster.
            return Replay((await FindOriginalAsync(request, cancellationToken))!, hash);
        }

        return await ExecuteAsync(recorded.Value.Transaction);
    }

    /// <summary>Checks the accounts and the rules, and saves the transaction as Pending.</summary>
    protected abstract Task<Result<AddOutcome>> RecordPendingAsync(
        TCommand request, RequestContext context, CancellationToken cancellationToken);

    private async Task<Result<TransactionResponse>> ExecuteAsync(Transaction transaction)
    {
        // From here on, a client that hangs up must not stop us halfway, so its token is not used.
        // The HttpClient timeout limits the waiting time.
        var executed = await Accounts.ExecuteAsync(transaction, CancellationToken.None);

        if (executed.IsFailure && executed.Error.Type == ErrorType.Unavailable)
        {
            // The money may have moved or not. Guessing would be wrong either way, so it stays Pending.
            _logger.LogWarning(
                "Transaction {TransactionId} stays pending: the Accounts service gave no answer", transaction.Id);
            return TransactionResponse.From(transaction);
        }

        if (executed.IsSuccess)
        {
            transaction.Complete(_clock.GetUtcNow().UtcDateTime);
        }
        else
        {
            transaction.Fail(executed.Error);
        }

        await Transactions.SaveChangesAsync(CancellationToken.None);
        return ToResult(transaction);
    }

    private Task<Transaction?> FindOriginalAsync(TCommand request, CancellationToken cancellationToken) =>
        Transactions.FindByKeyAsync(request.UserId, request.IdempotencyKey, cancellationToken);

    private static Result<TransactionResponse> Replay(Transaction original, string requestHash) =>
        original.RequestHash == requestHash ? ToResult(original) : TransactionErrors.IdempotencyKeyReused;

    // Built from the stored transaction only, so the first answer and every repeated one are the same.
    private static Result<TransactionResponse> ToResult(Transaction transaction) =>
        transaction.Status == TransactionStatus.Failed
            ? Error.Conflict(transaction.FailureCode!, transaction.FailureReason!)
            : TransactionResponse.From(transaction);
}
