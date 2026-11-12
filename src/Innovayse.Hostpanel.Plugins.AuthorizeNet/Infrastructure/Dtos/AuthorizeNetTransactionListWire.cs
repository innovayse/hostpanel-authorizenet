using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getUnsettledTransactionListRequest</c> and <c>getTransactionListRequest</c>.</summary>
/// <param name="Transactions">The transactions of the page; absent when there are none.</param>
/// <param name="TotalNumInResultSet">How many transactions the whole list holds, over all its pages.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetTransactionListWire(
    [property: JsonPropertyName("transactions")] IReadOnlyList<AuthorizeNetTransactionSummaryWire>? Transactions,
    [property: JsonPropertyName("totalNumInResultSet"),
        JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long? TotalNumInResultSet = null,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
