using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The billing and customer fields taken from what the host knows about the payer.</summary>
public sealed class AuthorizeNetPayersTests
{
    /// <summary>A name is split at its last word; a one word name is only a last name.</summary>
    /// <param name="name">The name the host knows.</param>
    /// <param name="first">The expected first name.</param>
    /// <param name="last">The expected last name.</param>
    [Theory]
    [InlineData("Ann Smith", "Ann", "Smith")]
    [InlineData("  Ann  Marie Smith ", "Ann  Marie", "Smith")]
    [InlineData("Cher", null, "Cher")]
    public void SplitName_SplitsAtTheLastWord(string name, string? first, string last)
    {
        var split = AuthorizeNetPayers.SplitName(name);

        Assert.NotNull(split);
        Assert.Equal(first, split.FirstName);
        Assert.Equal(last, split.LastName);
    }

    /// <summary>A missing or blank name gives nothing.</summary>
    /// <param name="name">The name the host knows.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SplitName_WithoutAName_GivesNothing(string? name)
    {
        Assert.Null(AuthorizeNetPayers.SplitName(name));
    }

    /// <summary>Each part of a name is cut to fifty characters.</summary>
    [Fact]
    public void SplitName_CutsEachPartToFiftyCharacters()
    {
        var split = AuthorizeNetPayers.SplitName(new string('a', 60) + " " + new string('b', 60));

        Assert.NotNull(split);
        Assert.Equal(50, split.FirstName!.Length);
        Assert.Equal(50, split.LastName.Length);
    }

    /// <summary>A phone number is kept when it fits twenty-five characters and dropped whole otherwise.</summary>
    /// <param name="phone">The number the host knows.</param>
    /// <param name="expected">The expected result.</param>
    [Theory]
    [InlineData(" +1 555 0100 ", "+1 555 0100")]
    [InlineData("1234567890123456789012345", "1234567890123456789012345")]
    [InlineData("12345678901234567890123456", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void UsablePhone_KeepsOnlyAPhoneThatFits(string? phone, string? expected)
    {
        Assert.Equal(expected, AuthorizeNetPayers.UsablePhone(phone));
    }

    /// <summary>A country is kept only as a two letter code, in upper case.</summary>
    /// <param name="country">The code the host knows.</param>
    /// <param name="expected">The expected result.</param>
    [Theory]
    [InlineData("us", "US")]
    [InlineData(" AM ", "AM")]
    [InlineData("USA", null)]
    [InlineData("1A", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void UsableCountry_KeepsOnlyAnAlphaTwoCode(string? country, string? expected)
    {
        Assert.Equal(expected, AuthorizeNetPayers.UsableCountry(country));
    }

    /// <summary>A customer id is kept when it is letters and digits within twenty characters, and never cut.</summary>
    /// <param name="customerRef">The reference the host keeps.</param>
    /// <param name="expected">The expected result.</param>
    [Theory]
    [InlineData("cus42", "cus42")]
    [InlineData("12345678901234567890", "12345678901234567890")]
    [InlineData("123456789012345678901", null)]
    [InlineData("cus-42", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void UsableCustomerId_KeepsOnlyAnIdThatFitsWhole(string? customerRef, string? expected)
    {
        Assert.Equal(expected, AuthorizeNetPayers.UsableCustomerId(customerRef));
    }
}
