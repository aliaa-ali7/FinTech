using System.Security.Cryptography;
using FinTech.BuildingBlocks.Domain;
using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Domain;

/// <summary>
/// Egyptian IBAN: "EG", 2 check digits, then 25 digits (bank 4, branch 4, account number 17).
/// The check digits catch typing mistakes before money goes to the wrong account.
/// </summary>
public sealed class Iban : ValueObject
{
    public const int Length = 29;

    private const string CountryCode = "EG";
    private const string CountryCodeAsDigits = "1416"; // ISO 13616: A = 10 ... E = 14, G = 16
    private const string BankAndBranch = "00990001";   // fictional bank
    private const int AccountNumberLength = 17;

    private Iban(string value) => Value = value;

    public string Value { get; }

    /// <summary>A new IBAN with a random account number, so numbers cannot be guessed from each other.</summary>
    public static Iban Generate()
    {
        var bban = BankAndBranch + RandomNumberGenerator.GetString("0123456789", AccountNumberLength);

        return new Iban(CountryCode + CheckDigits(bban) + bban);
    }

    /// <summary>Accepts the printed form with spaces and lower case; stores the compact form.</summary>
    public static Result<Iban> Create(string? value)
    {
        var compact = value?.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

        if (compact is not { Length: Length } ||
            !compact.StartsWith(CountryCode, StringComparison.Ordinal) ||
            !compact.Skip(CountryCode.Length).All(char.IsAsciiDigit) ||
            compact[2..4] != CheckDigits(compact[4..]))
        {
            return AccountErrors.InvalidIban;
        }

        return new Iban(compact);
    }

    public override string ToString() => Value;

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    // ISO 7064 mod 97-10: put the country and "00" behind the number; check digits = 98 - remainder.
    private static string CheckDigits(string bban)
    {
        var remainder = 0;

        // Digit by digit, because the whole number does not fit in a long.
        foreach (var digit in bban + CountryCodeAsDigits + "00")
        {
            remainder = ((remainder * 10) + (digit - '0')) % 97;
        }

        return (98 - remainder).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
    }
}
