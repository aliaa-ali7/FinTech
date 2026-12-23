using FinTech.BuildingBlocks.Domain;
using FinTech.Transactions.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace FinTech.Transactions.Infrastructure.Limits;

public sealed class DailyLimitOptions
{
    public const string SectionName = "DailyLimits";

    /// <summary>Limit per currency code. Fixed amounts, so a limit does not move with exchange rates.</summary>
    public Dictionary<string, decimal> OutgoingPerAccount { get; init; } = [];

    internal bool CoversAllCurrencies() =>
        Currency.Supported.All(currency => OutgoingPerAccount.GetValueOrDefault(currency.Code) > 0);
}

internal sealed class DailyLimits : IDailyLimits
{
    private readonly DailyLimitOptions _options;

    public DailyLimits(IOptions<DailyLimitOptions> options) => _options = options.Value;

    public decimal For(Currency currency) => _options.OutgoingPerAccount[currency.Code];
}
