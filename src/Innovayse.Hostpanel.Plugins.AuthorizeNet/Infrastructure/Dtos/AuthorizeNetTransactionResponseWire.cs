using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The outcome of a transaction inside the answer to <c>createTransactionRequest</c>.</summary>
/// <param name="ResponseCode">The response code; <c>1</c> is approved, anything else is not.</param>
/// <param name="TransId">The transaction id Authorize.Net assigned.</param>
/// <param name="Errors">The errors of a refused transaction.</param>
internal sealed record AuthorizeNetTransactionResponseWire(
    [property: JsonPropertyName("responseCode"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? ResponseCode,
    [property: JsonPropertyName("transId"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? TransId = null,
    [property: JsonPropertyName("errors")] IReadOnlyList<AuthorizeNetTransactionErrorWire>? Errors = null);
