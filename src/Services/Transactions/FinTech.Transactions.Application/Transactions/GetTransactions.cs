using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FinTech.Transactions.Domain;
using FluentValidation;

namespace FinTech.Transactions.Application.Transactions;

/// <param name="Type">Deposit, Withdrawal or Transfer.</param>
/// <param name="Status">Pending, Completed or Failed.</param>
/// <param name="From">First UTC day to include.</param>
/// <param name="To">Last UTC day to include.</param>
/// <param name="Search">Part of a transaction reference (6+ characters), or an exact amount.</param>
public sealed record GetTransactionsQuery(
    Guid UserId,
    Guid? AccountId,
    int Page,
    int PageSize,
    string? Type = null,
    string? Status = null,
    DateOnly? From = null,
    DateOnly? To = null,
    string? Search = null)
    : IQuery<PagedResponse<TransactionResponse>>
{
    internal TransactionFilter ToFilter() => new(
        AccountId,
        Type is null ? null : Enum.Parse<TransactionType>(Type, ignoreCase: true),
        Status is null ? null : Enum.Parse<TransactionStatus>(Status, ignoreCase: true),
        From?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        To?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        string.IsNullOrWhiteSpace(Search) ? null : Search.Trim());
}

internal sealed class GetTransactionsQueryValidator : AbstractValidator<GetTransactionsQuery>
{
    public GetTransactionsQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Type)
            .Must(type => Enum.TryParse<TransactionType>(type, ignoreCase: true, out _) && !int.TryParse(type, out _))
            .When(x => x.Type is not null)
            .WithMessage("Type must be Deposit, Withdrawal or Transfer.");
        RuleFor(x => x.Status)
            .Must(status => Enum.TryParse<TransactionStatus>(status, ignoreCase: true, out _) && !int.TryParse(status, out _))
            .When(x => x.Status is not null)
            .WithMessage("Status must be Pending, Completed or Failed.");
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From is not null && x.To is not null)
            .WithMessage("To must not be before From.");
        RuleFor(x => x.Search).MaximumLength(50);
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
            request.UserId, request.ToFilter(), request.Page, request.PageSize, cancellationToken);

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
