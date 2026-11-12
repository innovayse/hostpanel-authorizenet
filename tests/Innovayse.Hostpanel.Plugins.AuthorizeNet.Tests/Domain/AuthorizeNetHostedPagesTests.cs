using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The form that opens the Accept Hosted payment page and the credentials that open the API.</summary>
public sealed class AuthorizeNetHostedPagesTests
{
    /// <summary>
    /// The sandbox payment page is on the sandbox host and the production one on the production host, both over https.
    /// </summary>
    /// <param name="mode">The name of the mode.</param>
    /// <param name="host">The host the page must be on.</param>
    [Theory]
    [InlineData("Sandbox", "test.authorize.net")]
    [InlineData("Production", "accept.authorize.net")]
    public void FormFor_UsesTheHostOfTheMode(string mode, string host)
    {
        var form = AuthorizeNetHostedPages.FormFor(Enum.Parse<AuthorizeNetMode>(mode), "abc");

        var uri = new Uri(form.Action);
        Assert.Equal(Uri.UriSchemeHttps, uri.Scheme);
        Assert.Equal(host, uri.Host);
        Assert.Equal("/payment/payment", uri.AbsolutePath);
        Assert.Equal(string.Empty, uri.Query);
    }

    /// <summary>The token travels as the one <c>token</c> field, untouched, and never in the action.</summary>
    [Fact]
    public void FormFor_CarriesTheTokenAsTheOnlyField()
    {
        var form = AuthorizeNetHostedPages.FormFor(AuthorizeNetMode.Sandbox, "a+b/c=d&e=f#g");

        var field = Assert.Single(form.Fields);
        Assert.Equal("token", field.Key);
        Assert.Equal("a+b/c=d&e=f#g", field.Value);
        Assert.DoesNotContain("a+b", form.Action, StringComparison.Ordinal);
    }

    /// <summary>A blank token and an undefined mode are refused.</summary>
    [Fact]
    public void FormFor_RefusesABlankTokenAndAnUnknownMode()
    {
        Assert.Throws<ArgumentException>(() => AuthorizeNetHostedPages.FormFor(AuthorizeNetMode.Sandbox, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => AuthorizeNetHostedPages.FormFor((AuthorizeNetMode)0, "abc"));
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
