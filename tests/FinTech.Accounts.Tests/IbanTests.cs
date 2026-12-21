using System.Numerics;
using FinTech.Accounts.Domain;

namespace FinTech.Accounts.Tests;

public sealed class IbanTests
{
    // The example for Egypt in the official IBAN registry.
    private const string RegistryExample = "EG380019000500000000263180002";

    [Fact]
    public void Official_example_is_valid() =>
        Assert.Equal(RegistryExample, Iban.Create(RegistryExample).Value.Value);

    [Fact]
    public void Printed_form_is_accepted_and_stored_compact() =>
        Assert.Equal(Iban.Create(RegistryExample).Value, Iban.Create("eg38 0019 0005 0000 0000 2631 8000 2").Value);

    [Fact]
    public void Generated_ibans_are_valid_and_different()
    {
        var ibans = Enumerable.Range(0, 500).Select(_ => Iban.Generate()).ToList();

        Assert.Equal(ibans.Count, ibans.Distinct().Count());
        Assert.All(ibans, iban =>
        {
            Assert.Matches("^EG[0-9]{27}$", iban.Value);
            Assert.True(Iban.Create(iban.Value).IsSuccess);

            // Checked again with the rule from the standard: the rearranged number modulo 97 is 1.
            Assert.Equal(1, BigInteger.Parse(iban.Value[4..] + "1416" + iban.Value[2..4]) % 97);
        });
    }

    [Fact]
    public void Any_single_wrong_digit_is_detected()
    {
        for (var i = 2; i < RegistryExample.Length; i++)
        {
            var wrongDigit = (char)('0' + ((RegistryExample[i] - '0' + 1) % 10));
            var typo = RegistryExample[..i] + wrongDigit + RegistryExample[(i + 1)..];

            Assert.True(Iban.Create(typo).IsFailure, typo);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("EG38001900050000000026318000")] // too short
    [InlineData("EG3800190005000000002631800021")] // too long
    [InlineData("DE380019000500000000263180002")] // other country
    [InlineData("EG38001900050000000026318000X")] // letter
    public void Wrong_format_is_rejected(string? value) =>
        Assert.Equal(AccountErrors.InvalidIban, Iban.Create(value).Error);
}
