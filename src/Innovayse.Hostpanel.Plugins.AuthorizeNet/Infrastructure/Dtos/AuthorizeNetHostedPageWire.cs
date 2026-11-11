using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getHostedPaymentPageRequest</c>.</summary>
/// <param name="Token">The form token of the payment page; a credential for one payment, never logged.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetHostedPageWire(
    [property: JsonPropertyName("token")] string? Token,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
