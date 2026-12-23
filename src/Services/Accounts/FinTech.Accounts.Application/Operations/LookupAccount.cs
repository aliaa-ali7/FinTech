using FinTech.Accounts.Application.Abstractions;
using FinTech.Accounts.Domain;
using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Operations;

/// <summary>What other services may know about an account. No balance: they do not need it.</summary>
public sealed record AccountLookupResponse(Guid Id, Guid OwnerId, string Currency)
{
    internal static Result<AccountLookupResponse> From(Account? account) => account is null
        ? AccountErrors.NotFound
        : new AccountLookupResponse(account.Id, account.OwnerId, account.Currency.Code);
}

public sealed record LookupAccountQuery(Guid AccountId) : IQuery<AccountLookupResponse>;

internal sealed class LookupAccountQueryHandler : IQueryHandler<LookupAccountQuery, AccountLookupResponse>
{
    private readonly IAccountRepository _accounts;

    public LookupAccountQueryHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result<AccountLookupResponse>> HandleAsync(
        LookupAccountQuery request, CancellationToken cancellationToken) =>
        AccountLookupResponse.From(await _accounts.FindAsync(request.AccountId, cancellationToken));
}

public sealed record LookupAccountByIbanQuery(string Iban) : IQuery<AccountLookupResponse>;

internal sealed class LookupAccountByIbanQueryHandler : IQueryHandler<LookupAccountByIbanQuery, AccountLookupResponse>
{
    private readonly IAccountRepository _accounts;

    public LookupAccountByIbanQueryHandler(IAccountRepository accounts) => _accounts = accounts;

    public async Task<Result<AccountLookupResponse>> HandleAsync(
        LookupAccountByIbanQuery request, CancellationToken cancellationToken)
    {
        var iban = Iban.Create(request.Iban);

        return iban.IsFailure
            ? iban.Error
            : AccountLookupResponse.From(await _accounts.FindByIbanAsync(iban.Value, cancellationToken));
    }
}
