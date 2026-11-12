using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>One settled batch of the batch list.</summary>
/// <param name="BatchId">The batch id, written as text or as a number.</param>
internal sealed record AuthorizeNetBatchWire(
    [property: JsonPropertyName("batchId"), JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? BatchId);
