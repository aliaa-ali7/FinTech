using FinTech.BuildingBlocks.Application.Messaging;
using FinTech.BuildingBlocks.Results;
using FinTech.Transactions.Application.Abstractions;
using FluentValidation;

namespace FinTech.Transactions.Application.Transactions;

/// <summary>
/// Completed money in and out of the user's accounts per day and currency, for charts.
/// In: deposits and transfers received. Out: withdrawals and transfers sent. A transfer between two
/// of the user's own accounts is both. Days are UTC; both ends are included.
/// </summary>
/// <param name="From">First day; by default 29 days before <paramref name="To"/> (30 days in all).</param>
/// <param name="To">Last day; by default today.</param>
public sealed record GetTransactionSummaryQuery(Guid UserId, DateOnly? From, DateOnly? To)
    : IQuery<TransactionSummaryResponse>
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;

    internal (DateOnly From, DateOnly To) Resolve(DateOnly today)
    {
        var to = To ?? (From is { } from ? from.AddDays(DefaultDays - 1) : today);
        return (From ?? to.AddDays(-(DefaultDays - 1)), to);
    }
}

/// <param name="Totals">The whole period per currency.</param>
/// <param name="Days">Only days with movement, oldest first.</param>
public sealed record TransactionSummaryResponse(
    DateOnly From, DateOnly To, IReadOnlyList<CurrencyFlowResponse> Totals, IReadOnlyList<DailyFlowResponse> Days);

public sealed record CurrencyFlowResponse(string Currency, decimal MoneyIn, decimal MoneyOut);

public sealed record DailyFlowResponse(DateOnly Date, string Currency, decimal MoneyIn, decimal MoneyOut);

internal sealed class GetTransactionSummaryQueryValidator : AbstractValidator<GetTransactionSummaryQuery>
{
    public GetTransactionSummaryQueryValidator(TimeProvider clock)
    {
        RuleFor(x => x).Custom((query, context) =>
        {
            var (from, to) = query.Resolve(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
            if (from > to)
            {
                context.AddFailure("to", "To must not be before From.");
            }
            else if (to.DayNumber - from.DayNumber >= GetTransactionSummaryQuery.MaxDays)
            {
                context.AddFailure("from", $"The period can be at most {GetTransactionSummaryQuery.MaxDays} days.");
            }
        });
    }
}

internal sealed class GetTransactionSummaryQueryHandler
    : IQueryHandler<GetTransactionSummaryQuery, TransactionSummaryResponse>
{
    private readonly ITransactionStore _transactions;
    private readonly TimeProvider _clock;

    public GetTransactionSummaryQueryHandler(ITransactionStore transactions, TimeProvider clock)
    {
        _transactions = transactions;
        _clock = clock;
    }

    public async Task<Result<TransactionSummaryResponse>> HandleAsync(
        GetTransactionSummaryQuery request, CancellationToken cancellationToken)
    {
        var (from, to) = request.Resolve(DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime));

        var flows = await _transactions.SummarizeAsync(
            request.UserId,
            from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            cancellationToken);

        var days = flows
            .Select(f => new DailyFlowResponse(f.Date, f.Currency.Code, Normalize(f.MoneyIn), Normalize(f.MoneyOut)))
            .ToList();

        // Totals are added here, with exact decimals, so the browser never does money arithmetic.
        var totals = flows
            .GroupBy(f => f.Currency.Code)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new CurrencyFlowResponse(
                g.Key, Normalize(g.Sum(f => f.MoneyIn)), Normalize(g.Sum(f => f.MoneyOut))))
            .ToList();

        return new TransactionSummaryResponse(from, to, totals, days);
    }

    // The database keeps 4 decimals: 1000.0000 becomes 1000.
    private static decimal Normalize(decimal value) => value / 1.000000000000000000000000000000000m;
}
