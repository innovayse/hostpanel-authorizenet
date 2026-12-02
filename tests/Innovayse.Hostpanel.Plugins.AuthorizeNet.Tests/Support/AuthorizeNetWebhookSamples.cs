using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>
/// Webhook deliveries as the host forwards them to the plugin. The body follows the payment notification Authorize.Net
/// documents at https://developer.authorize.net/api/reference/features/webhooks.html: <c>notificationId</c>,
/// <c>eventType</c>, <c>eventDate</c>, <c>webhookId</c> and a <c>payload</c> that names the transaction by its id and
/// carries no invoice number.
/// </summary>
internal static class AuthorizeNetWebhookSamples
{
    /// <summary>The name of the header that carries the signature, as the host forwards it.</summary>
    public const string SignatureHeader = "X-ANET-Signature";

    /// <summary>Builds the body of a payment notification.</summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="id">The transaction id as the JSON text of the member.</param>
    /// <param name="entityName">The entity the payload describes.</param>
    /// <returns>The JSON.</returns>
    public static string Body(
        string eventType = "net.authorize.payment.authcapture.created",
        string id = "\"" + AuthorizeNetSamples.TransactionId + "\"",
        string entityName = "transaction")
    {
        return "{\"notificationId\":\"00000000-0000-0000-0000-000000000001\",\"eventType\":\"" + eventType
            + "\",\"eventDate\":\"2026-01-02T03:04:05.678Z\",\"webhookId\":\"00000000-0000-0000-0000-000000000002\","
            + "\"payload\":{\"responseCode\":1,\"authCode\":\"ABC123\",\"avsResponse\":\"Y\",\"authAmount\":10.50,"
            + "\"entityName\":\"" + entityName + "\",\"id\":" + id + "}}";
    }

    /// <summary>Signs a body the way Authorize.Net does. It is written out here so the tests do not check the plugin
    /// against its own code.</summary>
    /// <param name="body">The body.</param>
    /// <param name="key">The Signature Key.</param>
    /// <returns>The header value: <c>sha512=</c> and the upper case hexadecimal HMAC SHA-512 of the bytes.</returns>
    public static string Sign(string body, string key = GatewayHarness.SandboxSignatureKey)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(key));
        return "sha512=" + Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body)));
    }

    /// <summary>Builds the call the host forwards for a delivery.</summary>
    /// <param name="body">The request body.</param>
    /// <param name="signature">The signature header values; none sends no header.</param>
    /// <param name="host">The host facts of the call.</param>
    /// <param name="area">The area the call came through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <returns>The call.</returns>
    public static PluginCall Delivery(
        string body,
        IReadOnlyList<string> signature,
        IPluginHostApi host,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook")
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (signature.Count > 0)
        {
            headers[SignatureHeader] = signature;
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new NoStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>A plugin store the webhook never uses, so every member refuses and a test fails loudly if the plugin
    /// starts to.</summary>
    private sealed class NoStore : IPluginStore
    {
        /// <inheritdoc/>
        public Task<string?> GetAsync(string key, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task SetAsync(string key, string value, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<bool> RemoveAsync(string key, CancellationToken ct)
        {
            throw new NotSupportedException();
        }
    }
}
