using FinTech.BuildingBlocks.Domain;

namespace FinTech.Transactions.Application.Abstractions;

public interface IDailyLimits
{
    /// <summary>How much may leave one account of this currency per UTC day.</summary>
    decimal For(Currency currency);
}
