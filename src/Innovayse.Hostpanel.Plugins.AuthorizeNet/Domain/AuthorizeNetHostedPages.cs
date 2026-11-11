using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>Builds the address of the Accept Hosted payment page, which is always an address of Authorize.Net's own host for the mode.</summary>
internal static class AuthorizeNetHostedPages
{
    /// <summary>The host of the sandbox payment page.</summary>
    private const string SandboxHost = "test.authorize.net";

    /// <summary>The host of the production payment page.</summary>
    private const string ProductionHost = "accept.authorize.net";

    /// <summary>The path of the payment page on both hosts.</summary>
    private const string PagePath = "/payment/payment";

    /// <summary>The query member that carries the form token.</summary>
    private const string TokenMember = "token";

    /// <summary>
    /// Builds the address the payer is sent to. The host comes from the mode and never from an answer of Authorize.Net, so
    /// the payer cannot be sent to a foreign address; only the form token, which Authorize.Net issued for one payment and
    /// which lapses after fifteen minutes, is appended, percent-encoded.
    /// </summary>
    /// <param name="mode">The mode the token was issued in.</param>
    /// <param name="token">The form token from <c>getHostedPaymentPageRequest</c>.</param>
    /// <returns>The https address of the payment page with the token.</returns>
    /// <exception cref="ArgumentException"><paramref name="token"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static string UrlFor(AuthorizeNetMode mode, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var host = mode switch
        {
            AuthorizeNetMode.Sandbox => SandboxHost,
            AuthorizeNetMode.Production => ProductionHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Authorize.Net mode."),
        };
        return $"https://{host}{PagePath}?{TokenMember}={Uri.EscapeDataString(token)}";
    }
}
