using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FluentValidation;

namespace FinTech.Transactions.Application.Transactions;

public sealed record GetTransactionsQuery(Guid UserId, Guid? AccountId, int Page, int PageSize)
    : IQuery<PagedResponse<TransactionResponse>>;

internal sealed class GetTransactionsQueryValidator : AbstractValidator<GetTransactionsQuery>
{
    public GetTransactionsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

internal sealed class GetTransactionsQueryHandler
    : IQueryHandler<GetTransactionsQuery, PagedResponse<TransactionResponse>>
{
    private readonly IAccountsClient _accounts;
    private readonly ITransactionStore _transactions;

    public GetTransactionsQueryHandler(IAccountsClient accounts, ITransactionStore transactions)
    {
        _accounts = accounts;
        _transactions = transactions;
    }

    public async Task<Result<PagedResponse<TransactionResponse>>> HandleAsync(
        GetTransactionsQuery request, CancellationToken cancellationToken)
    {
        if (request.AccountId is { } accountId)
        {
            var account = await _accounts.FindOwnedAsync(accountId, request.UserId, cancellationToken);
            if (account.IsFailure)
            {
                return account.Error;
            }
        }

        var (items, totalCount) = await _transactions.ListVisibleAsync(
            request.UserId, request.AccountId, request.Page, request.PageSize, cancellationToken);

        return new PagedResponse<TransactionResponse>(
            [.. items.Select(TransactionResponse.From)], request.Page, request.PageSize, totalCount);
    }
}

public sealed record GetTransactionQuery(Guid TransactionId, Guid UserId) : IQuery<TransactionResponse>;

internal sealed class GetTransactionQueryHandler : IQueryHandler<GetTransactionQuery, TransactionResponse>
{
    private readonly ITransactionStore _transactions;

    public GetTransactionQueryHandler(ITransactionStore transactions) => _transactions = transactions;

    public async Task<Result<TransactionResponse>> HandleAsync(
        GetTransactionQuery request, CancellationToken cancellationToken) =>
        await _transactions.FindVisibleAsync(request.TransactionId, request.UserId, cancellationToken) is { } found
            ? TransactionResponse.From(found)
            : TransactionErrors.NotFound;
}
