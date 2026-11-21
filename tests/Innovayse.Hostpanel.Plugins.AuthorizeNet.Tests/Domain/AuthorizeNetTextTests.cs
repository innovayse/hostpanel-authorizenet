using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The cutting of free text to a field length.</summary>
public sealed class AuthorizeNetTextTests
{
    /// <summary>A text that fits is returned as it is.</summary>
    [Fact]
    public void Cut_WithATextThatFits_ReturnsItUnchanged()
    {
        Assert.Equal("abc", AuthorizeNetText.Cut("abc", 3));
    }

    /// <summary>A longer text is cut to the field length.</summary>
    [Fact]
    public void Cut_WithALongerText_CutsToTheLength()
    {
        Assert.Equal("ab", AuthorizeNetText.Cut("abcd", 2));
    }

    /// <summary>A surrogate pair that straddles the cut is dropped whole, never left as half a character.</summary>
    [Fact]
    public void Cut_WithAPairOnTheBoundary_DropsThePairWhole()
    {
        var cut = AuthorizeNetText.Cut("ab\U0001F600cd", 3);

        Assert.Equal("ab", cut);
    }

    /// <summary>A surrogate pair that ends exactly at the cut is kept.</summary>
    [Fact]
    public void Cut_WithAPairEndingAtTheBoundary_KeepsThePair()
    {
        Assert.Equal("ab\U0001F600", AuthorizeNetText.Cut("ab\U0001F600cd", 4));
    }
}
