using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Operations;

/// <summary>A balance change requested by another service.</summary>
public interface IAccountOperation : ICommand
{
    /// <summary>Chosen by the caller. Sending the same operation again never applies it twice.</summary>
    Guid OperationId { get; }

    string Fingerprint { get; }

    /// <summary>The accounts the operation changes.</summary>
    IReadOnlyCollection<Guid> AccountIds { get; }
}

/// <summary>
/// Applies an operation exactly once and always answers with the original result.
/// </summary>
internal abstract class AccountOperationHandler<TOperation> : ICommandHandler<TOperation>
    where TOperation : IAccountOperation
{
    private const int MaxAttempts = 6;

    private readonly TimeProvider _clock;

    protected AccountOperationHandler(IAccountRepository accounts, TimeProvider clock)
    {
        Accounts = accounts;
        _clock = clock;
    }

    protected IAccountRepository Accounts { get; }

    public async Task<Result> HandleAsync(TOperation request, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            // Locked before anything is read, so the check below and the balance are both current.
            // A repeat of the same operation waits here too, and then finds it processed.
            await using var locked = await Accounts.LockAsync(request.AccountIds, cancellationToken);

            if (await Accounts.FindOperationAsync(request.OperationId, cancellationToken) is { } processed)
            {
                return processed.Fingerprint == request.Fingerprint
                    ? processed.ToResult()
                    : AccountErrors.OperationIdReused;
            }

            var result = await ApplyAsync(request, cancellationToken);
            if (result.IsFailure)
            {
                // A failed transfer may have debited the source in memory; that must never be saved.
                Accounts.DiscardChanges();
            }

            // Failures are remembered too. Otherwise a retry could succeed later, after the caller
            // was already told that the operation failed.
            Accounts.AddOperation(new ProcessedOperation(
                request.OperationId, request.Fingerprint, result, _clock.GetUtcNow().UtcDateTime));

            if ((await Accounts.SaveChangesAsync(cancellationToken)).IsSuccess)
            {
                await locked.CommitAsync(cancellationToken);
                return result;
            }

            // Rare now: a customer request (close, freeze) changed the account at the same moment.
            // Nothing was saved, so start again with fresh data.
            Accounts.DiscardChanges();
            await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(10, 40) * attempt), cancellationToken);
        }

        return AccountErrors.ConcurrencyConflict;
    }

    protected abstract Task<Result> ApplyAsync(TOperation request, CancellationToken cancellationToken);
}
