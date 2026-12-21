using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Domain;

/// <summary>A supported ISO 4217 currency. There is no way to create an unsupported one.</summary>
public sealed class Currency : ValueObject
{
    public static readonly Currency Egp = new("EGP");
    public static readonly Currency Usd = new("USD");
    public static readonly Currency Eur = new("EUR");

    public static readonly IReadOnlyList<Currency> Supported = [Egp, Usd, Eur];

    private Currency(string code) => Code = code;

    public string Code { get; }

    public static Result<Currency> FromCode(string? code)
    {
        var currency = Supported.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));

        return currency is null ? AccountErrors.UnsupportedCurrency : currency;
    }

    public override string ToString() => Code;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Code;
    }
}
