using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The address of the Accept Hosted payment page and the credentials that open the API.</summary>
public sealed class AuthorizeNetHostedPagesTests
{
    /// <summary>The sandbox payment page is on the sandbox host and the production one on the production host, both over https.</summary>
    /// <param name="mode">The name of the mode.</param>
    /// <param name="host">The host the page must be on.</param>
    [Theory]
    [InlineData("Sandbox", "test.authorize.net")]
    [InlineData("Production", "accept.authorize.net")]
    public void UrlFor_UsesTheHostOfTheMode(string mode, string host)
    {
        var uri = new Uri(AuthorizeNetHostedPages.UrlFor(Enum.Parse<AuthorizeNetMode>(mode), "abc"));

        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.Equal(host, uri.Host);
        Assert.Equal("/payment/payment", uri.AbsolutePath);
    }

    /// <summary>The token is percent-encoded, so it cannot add a member or change the path.</summary>
    [Fact]
    public void UrlFor_EncodesTheToken()
    {
        var url = AuthorizeNetHostedPages.UrlFor(AuthorizeNetMode.Sandbox, "a+b/c=d&e=f#g");

        Assert.Equal("https://test.authorize.net/payment/payment?token=a%2Bb%2Fc%3Dd%26e%3Df%23g", url);
    }

    /// <summary>A blank token and an undefined mode are refused.</summary>
    [Fact]
    public void UrlFor_RefusesABlankTokenAndAnUnknownMode()
    {
        Assert.Throws<ArgumentException>(() => AuthorizeNetHostedPages.UrlFor(AuthorizeNetMode.Sandbox, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => AuthorizeNetHostedPages.UrlFor((AuthorizeNetMode)0, "abc"));
    }

    /// <summary>Printing the credentials shows neither value, and blank values are refused.</summary>
    [Fact]
    public void Credentials_DoNotPrintTheirValues()
    {
        var credentials = new AuthorizeNetCredentials("login-synthetic", "key-synthetic");

        Assert.DoesNotContain("login-synthetic", credentials.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("key-synthetic", credentials.ToString(), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new AuthorizeNetCredentials(" ", "key"));
        Assert.Throws<ArgumentException>(() => new AuthorizeNetCredentials("login", ""));
    }
}
