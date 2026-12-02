using System.Net;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>
/// Receives the Authorize.Net webhook the host forwards to the plugin's callback route. A delivery is a hint and never
/// proof: the endpoint never marks a payment paid. For a signed payment event it reads the named transaction to learn
/// its invoice number, which is the gateway order id, and asks the host to read that order; the host then calls
/// <see cref="AuthorizeNetPaymentGateway.GetStatusAsync(string, CancellationToken)"/>, which reads Authorize.Net's own
/// state.
/// </summary>
/// <remarks>
/// The signature is the HMAC SHA-512 of the raw body made with the Signature Key, and it is checked before the body is
/// read as JSON. A missing, wrong or unverifiable signature is refused with a plain answer that says nothing about why.
/// Authorize.Net delivers again anything that is not answered 200, so a signed event the plugin does not act on, or one
/// that names a transaction this plugin could not have made, is acknowledged. A host without the payment capability
/// still gets an acknowledgement: the host reads pending orders on its own schedule.
/// </remarks>
internal sealed class AuthorizeNetWebhookEndpoint
{
    /// <summary>
    /// The callback path declared in <c>plugin.json</c> under <c>api.callbacks</c>; the host serves it at
    /// <c>/api/plugins/authorizenet/callback/webhook</c>.
    /// </summary>
    public const string Route = "/webhook";

    /// <summary>
    /// The most bytes a delivery body may have. It is the plugin's own bound, far above the size of an event, and it is
    /// checked before the body is hashed, so a request nobody has verified yet cannot make the plugin work on an
    /// arbitrarily large document.
    /// </summary>
    public const int MaxBodyBytes = 256 * 1024;

    /// <summary>The media type of every answer: Authorize.Net reads only the status.</summary>
    private const string TextPlain = MediaTypeNames.Text.Plain + "; charset=utf-8";

    /// <summary>The body of an accepted delivery.</summary>
    private const string Acknowledged = "ok";

    /// <summary>The body of a delivery that failed verification; it names nothing about why, so it teaches
    /// nothing.</summary>
    private const string Refused = "Invalid webhook";

    /// <summary>The body of a delivery the plugin could not act on yet and wants delivered again.</summary>
    private const string TryAgain = "Try again later";

    /// <summary>The error code of the problem answered for a call that is not the declared route.</summary>
    private const string RouteNotFoundCode = "route_not_found";

    /// <summary>The Signature Key that signs deliveries, or <see langword="null"/> when none is saved; never
    /// logged.</summary>
    private readonly string? _signatureKey;

    /// <summary>Builds the client that reads a transaction; it fails when the credentials are not saved.</summary>
    private readonly Func<IAuthorizeNetApi> _clientFactory;

    /// <summary>Structured logger; it never receives a header, a body or the key.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="AuthorizeNetWebhookEndpoint"/> class.</summary>
    /// <param name="signatureKey">The key that signs deliveries, or <see langword="null"/> when none is saved.</param>
    /// <param name="clientFactory">Builds the client that reads a transaction.</param>
    /// <param name="logger">Structured logger.</param>
    public AuthorizeNetWebhookEndpoint(string? signatureKey, Func<IAuthorizeNetApi> clientFactory, ILogger logger)
    {
        _signatureKey = signatureKey;
        _clientFactory = clientFactory;
        _logger = logger;
    }

    /// <summary>Builds the answer for a delivery the plugin could not act on yet, so Authorize.Net sends it
    /// again.</summary>
    /// <returns>A 503 raw reply that says nothing about why.</returns>
    public static PluginReply Unavailable()
    {
        return Text(HttpStatusCode.ServiceUnavailable, TryAgain);
    }

    /// <summary>Answers one delivery.</summary>
    /// <param name="call">The callback call the host forwarded: raw body and headers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A raw reply: 200 for an accepted delivery and 400 for a refused one.</returns>
    /// <exception cref="InvalidOperationException">
    /// The credentials needed to read the transaction are not saved.
    /// </exception>
    /// <exception cref="Infrastructure.Exceptions.AuthorizeNetApiException">
    /// Authorize.Net refused the read or could not be reached; the caller answers it with <see cref="Unavailable"/>.
    /// </exception>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != Route)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem((int)HttpStatusCode.NotFound, RouteNotFoundCode);
        }

        if (string.IsNullOrWhiteSpace(_signatureKey))
        {
            _logger.LogWarning(
                "An Authorize.Net webhook arrived but the plugin has no signature key, so it cannot be verified");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        if (call.Body.Length > MaxBodyBytes)
        {
            _logger.LogWarning(
                "An Authorize.Net webhook was refused: its body is larger than the {Limit} bytes allowed",
                MaxBodyBytes);
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        if (!AuthorizeNetWebhookSignature.IsValid(call.Body.Span, SingleHeader(call), _signatureKey))
        {
            _logger.LogWarning("An Authorize.Net webhook was refused: its signature is missing or does not match");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        var delivery = AuthorizeNetWebhookEvent.Read(call.Body);
        if (delivery is null)
        {
            _logger.LogWarning("A signed Authorize.Net webhook was refused: its body is not an event");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        // Anything but a payment event that names a transaction is none of this plugin's business, and is
        // acknowledged so Authorize.Net does not deliver it again.
        if (delivery.Kind == AuthorizeNetWebhookEventKind.Payment
            && delivery.TransactionId is { } transactionId
            && call.Host is IPluginHostPaymentApi host)
        {
            await RequestReadAsync(host, transactionId, ct);
        }

        return Text(HttpStatusCode.OK, Acknowledged);
    }

    /// <summary>Builds a plain text answer.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The raw reply.</returns>
    private static PluginReply Text(HttpStatusCode status, string body)
    {
        return PluginReply.Raw((int)status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>Reads the signature header, which must be present exactly once.</summary>
    /// <param name="call">The call.</param>
    /// <returns>The value, or <see langword="null"/> when the header is missing or sent more than once.</returns>
    private static string? SingleHeader(PluginCall call)
    {
        foreach (var (key, values) in call.Headers)
        {
            if (string.Equals(key, AuthorizeNetWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            {
                return values.Count == 1 ? values[0] : null;
            }
        }

        return null;
    }

    /// <summary>
    /// Reads the named transaction at Authorize.Net and, when it was made under a payment reference of this plugin,
    /// asks the host to read that order. The answer must be for the transaction asked about, so a delivery can never
    /// point the host at another payment.
    /// </summary>
    /// <param name="host">The host facts of the call.</param>
    /// <param name="transactionId">The transaction id the delivery names.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the host was asked, or when there was nothing to ask.</returns>
    private async Task RequestReadAsync(IPluginHostPaymentApi host, string transactionId, CancellationToken ct)
    {
        var transaction = await _clientFactory().GetTransactionAsync(transactionId, ct);
        if (string.Equals(transaction.TransactionId, transactionId, StringComparison.Ordinal)
            && transaction.InvoiceNumber is { } reference
            && AuthorizeNetReferences.IsValidReference(reference))
        {
            await host.RequestOrderReadAsync(reference, ct);
        }
    }
}
