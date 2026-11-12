using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getTransactionDetailsRequest</c>.</summary>
/// <param name="Transaction">The transaction.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetTransactionDetailsWire(
    [property: JsonPropertyName("transaction")] AuthorizeNetTransactionWire? Transaction,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
