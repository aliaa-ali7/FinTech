using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Accounts;

public sealed record GetMyAccountsQuery(Guid UserId) : IQuery<IReadOnlyList<AccountResponse>>;

internal sealed class GetMyAccountsQueryHandler : IQueryHandler<GetMyAccountsQuery, IReadOnlyList<AccountResponse>>
{
    private readonly IAccountRepository _accounts;

    public GetMyAccountsQueryHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result<IReadOnlyList<AccountResponse>>> HandleAsync(
        GetMyAccountsQuery request, CancellationToken cancellationToken)
    {
        var accounts = await _accounts.ListByOwnerAsync(request.UserId, cancellationToken);

        return accounts.Select(AccountResponse.From).ToList();
    }
}

public sealed record GetAccountQuery(Guid AccountId, Guid UserId) : IQuery<AccountResponse>;

internal sealed class GetAccountQueryHandler : IQueryHandler<GetAccountQuery, AccountResponse>
{
    private readonly IAccountRepository _accounts;

    public GetAccountQueryHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result<AccountResponse>> HandleAsync(
        GetAccountQuery request, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindAsync(request.AccountId, cancellationToken);

        // Someone else's account looks exactly like one that does not exist.
        return account is not null && account.IsOwnedBy(request.UserId)
            ? AccountResponse.From(account)
            : AccountErrors.NotFound;
    }
}
