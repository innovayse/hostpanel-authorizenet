using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getSettledBatchListRequest</c>.</summary>
/// <param name="BatchList">The batches settled in the asked range; absent when there are none.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetBatchListWire(
    [property: JsonPropertyName("batchList")] IReadOnlyList<AuthorizeNetBatchWire>? BatchList,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
