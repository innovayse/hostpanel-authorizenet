using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// Builds the form that opens the Accept Hosted payment page. The page is opened with an HTML form POST that carries
/// the form token as the <c>token</c> field, and its address is always one of Authorize.Net's own hosts for the mode.
/// </summary>
internal static class AuthorizeNetHostedPages
{
    /// <summary>The host of the sandbox payment page.</summary>
    private const string SandboxHost = "test.authorize.net";

    /// <summary>The host of the production payment page.</summary>
    private const string ProductionHost = "accept.authorize.net";

    /// <summary>The path of the payment page on both hosts.</summary>
    private const string PagePath = "/payment/payment";

    /// <summary>The name of the form field that carries the form token.</summary>
    private const string TokenField = "token";

    /// <summary>
    /// Builds the form the payer's browser posts. The action comes from the mode and never from an answer of
    /// Authorize.Net, so the payer cannot be sent to a foreign address; the only field is the form token, which
    /// Authorize.Net issued for one payment and which lapses after fifteen minutes.
    /// </summary>
    /// <param name="mode">The mode the token was issued in.</param>
    /// <param name="token">The form token from <c>getHostedPaymentPageRequest</c>.</param>
    /// <returns>The https action of the payment page and the token field.</returns>
    /// <exception cref="ArgumentException"><paramref name="token"/> is null, empty or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static PaymentFormPost FormFor(AuthorizeNetMode mode, string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var host = mode switch
        {
            AuthorizeNetMode.Sandbox => SandboxHost,
            AuthorizeNetMode.Production => ProductionHost,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Authorize.Net mode."),
        };
        return new PaymentFormPost(
            $"https://{host}{PagePath}",
            [new KeyValuePair<string, string>(TokenField, token)]);
    }
}
