using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Accounts;

public sealed record CloseAccountCommand(Guid AccountId, Guid UserId) : ICommand;

internal sealed class CloseAccountCommandHandler : ICommandHandler<CloseAccountCommand>
{
    private readonly IAccountRepository _accounts;

    public CloseAccountCommandHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result> HandleAsync(CloseAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindAsync(request.AccountId, cancellationToken);
        if (account is null || !account.IsOwnedBy(request.UserId))
        {
            return AccountErrors.NotFound;
        }

        var closed = account.Close();
        return closed.IsSuccess ? await _accounts.SaveChangesAsync(cancellationToken) : closed;
    }
}
