using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The currencies Authorize.Net charges in and the exact conversion between minor units and decimal
/// text.</summary>
public sealed class AuthorizeNetCurrenciesTests
{
    /// <summary>The one currency the conversion tests run in.</summary>
    private static readonly AuthorizeNetCurrency Dollar = AuthorizeNetCurrencies.FromAlpha("USD")!;

    /// <summary>A code is found in any case and carries its numeric code and two decimals.</summary>
    /// <param name="alpha">The code as an administrator might write it.</param>
    /// <param name="numeric">The ISO 4217 numeric code it must map to.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("usd", "840")]
    [InlineData("EUR", "978")]
    [InlineData("AUD", "036")]
    [InlineData("NZD", "554")]
    public void FromAlpha_FindsASupportedCurrency(string alpha, string numeric)
    {
        var currency = AuthorizeNetCurrencies.FromAlpha(alpha);

        Assert.NotNull(currency);
        Assert.Equal(numeric, currency.Numeric);
        Assert.Equal(2, currency.MinorExponent);
    }

    /// <summary>A currency Authorize.Net does not charge in, and an empty code, find nothing.</summary>
    /// <param name="alpha">The code.</param>
    [Theory]
    [InlineData("JPY")]
    [InlineData("")]
    [InlineData(null)]
    public void FromAlpha_FindsNothingForAnUnsupportedCurrency(string? alpha)
    {
        Assert.Null(AuthorizeNetCurrencies.FromAlpha(alpha));
    }

    /// <summary>Minor units are written with a dot and exactly two decimals.</summary>
    /// <param name="minor">The amount in minor units.</param>
    /// <param name="text">The text it must be written as.</param>
    [Theory]
    [InlineData(1050L, "10.50")]
    [InlineData(5L, "0.05")]
    [InlineData(100L, "1.00")]
    [InlineData(9223372036854775807L, "92233720368547758.07")]
    public void ToValueText_WritesExactDecimals(long minor, string text)
    {
        Assert.Equal(text, AuthorizeNetCurrencies.ToValueText(minor, Dollar));
    }

    /// <summary>A zero or negative amount is never written.</summary>
    /// <param name="minor">The amount in minor units.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void ToValueText_RefusesAnAmountThatIsNotPositive(long minor)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AuthorizeNetCurrencies.ToValueText(minor, Dollar));
    }

    /// <summary>Text with at most two decimals reads back to the exact minor units, including the largest amount a long
    /// holds.</summary>
    /// <param name="text">The text as Authorize.Net writes it.</param>
    /// <param name="minor">The minor units it must read as.</param>
    [Theory]
    [InlineData("10.50", 1050L)]
    [InlineData("10.5", 1050L)]
    [InlineData("10", 1000L)]
    [InlineData("0.01", 1L)]
    [InlineData("92233720368547758.07", 9223372036854775807L)]
    public void ToMinor_ReadsExactText(string text, long minor)
    {
        Assert.Equal(minor, AuthorizeNetCurrencies.ToMinor(text, Dollar));
    }

    /// <summary>Anything that is not an exact, positive amount in the currency reads as nothing: it is never rounded
    /// and never overflows.</summary>
    /// <param name="text">The text as Authorize.Net might write it.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("0.00")]
    [InlineData("-10.50")]
    [InlineData("10.505")]
    [InlineData("1e2")]
    [InlineData("1,050.00")]
    [InlineData(" 10.50")]
    [InlineData("92233720368547758.08")]
    [InlineData("99999999999999999999999999")]
    public void ToMinor_ReadsNothingForAnAmountThatIsNotExact(string? text)
    {
        Assert.Null(AuthorizeNetCurrencies.ToMinor(text, Dollar));
    }
}
