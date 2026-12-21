using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Accounts;

// Admin commands: they work on any account, so there is no ownership check. The endpoint requires the Admin policy.

public sealed record FreezeAccountCommand(Guid AccountId) : ICommand;

internal sealed class FreezeAccountCommandHandler : ICommandHandler<FreezeAccountCommand>
{
    private readonly IAccountRepository _accounts;

    public FreezeAccountCommandHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result> HandleAsync(FreezeAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return AccountErrors.NotFound;
        }

        var frozen = account.Freeze();
        return frozen.IsSuccess ? await _accounts.SaveChangesAsync(cancellationToken) : frozen;
    }
}

public sealed record UnfreezeAccountCommand(Guid AccountId) : ICommand;

internal sealed class UnfreezeAccountCommandHandler : ICommandHandler<UnfreezeAccountCommand>
{
    private readonly IAccountRepository _accounts;

    public UnfreezeAccountCommandHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result> HandleAsync(UnfreezeAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return AccountErrors.NotFound;
        }

        var unfrozen = account.Unfreeze();
        return unfrozen.IsSuccess ? await _accounts.SaveChangesAsync(cancellationToken) : unfrozen;
    }
}
