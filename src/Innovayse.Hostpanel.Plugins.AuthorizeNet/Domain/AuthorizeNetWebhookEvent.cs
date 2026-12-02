using System.Text.Json;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// A webhook delivery as the plugin understands it: what it announces and which transaction it names. It is a hint,
/// never proof, so it carries nothing else. Authorize.Net's payment notification names the transaction by its id and
/// does not carry the invoice number.
/// </summary>
/// <param name="Kind">What the delivery announces.</param>
/// <param name="TransactionId">The transaction id the delivery names, when it names a usable one.</param>
internal sealed record AuthorizeNetWebhookEvent(AuthorizeNetWebhookEventKind Kind, string? TransactionId)
{
    /// <summary>The start of the name of every payment event, for example
    /// <c>net.authorize.payment.authcapture.created</c>.</summary>
    private const string PaymentEventPrefix = "net.authorize.payment.";

    /// <summary>The <c>entityName</c> of a payload that describes a transaction.</summary>
    private const string TransactionEntity = "transaction";

    /// <summary>Reads a delivery body.</summary>
    /// <param name="body">The raw body of a delivery whose signature was already checked.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not a JSON object.</returns>
    public static AuthorizeNetWebhookEvent? Read(ReadOnlyMemory<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var isPayment = TextOf(root, "eventType")?.StartsWith(PaymentEventPrefix, StringComparison.Ordinal) == true;
            if (!isPayment || !root.TryGetProperty("payload", out var payload)
                || payload.ValueKind != JsonValueKind.Object
                || TextOf(payload, "entityName") != TransactionEntity)
            {
                return new AuthorizeNetWebhookEvent(AuthorizeNetWebhookEventKind.Other, null);
            }

            var id = TextOf(payload, "id");
            return new AuthorizeNetWebhookEvent(
                AuthorizeNetWebhookEventKind.Payment,
                AuthorizeNetReferences.IsValidTransactionId(id) ? id : null);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Reads a member as text; a number is read as its digits.</summary>
    /// <param name="element">The JSON object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or is neither a string nor a
    /// number.</returns>
    private static string? TextOf(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var member))
        {
            return null;
        }

        return member.ValueKind switch
        {
            JsonValueKind.String => member.GetString(),
            JsonValueKind.Number => member.GetRawText(),
            _ => null,
        };
    }
}
