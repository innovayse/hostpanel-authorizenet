using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>createTransactionRequest</c>.</summary>
/// <param name="TransactionResponse">The outcome of the transaction.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetCreateTransactionWire(
    [property: JsonPropertyName("transactionResponse")] AuthorizeNetTransactionResponseWire? TransactionResponse,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
