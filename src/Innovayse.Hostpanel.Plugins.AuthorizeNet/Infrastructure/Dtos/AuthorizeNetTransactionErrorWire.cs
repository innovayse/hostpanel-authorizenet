using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>
/// One error of a transaction response. Authorize.Net also writes a free-text <c>errorText</c>; it is deliberately not
/// read,
/// because it can repeat what was sent.
/// </summary>
/// <param name="ErrorCode">The error code, for example <c>54</c> for a refund the transaction does not allow.</param>
internal sealed record AuthorizeNetTransactionErrorWire([property: JsonPropertyName("errorCode")] string? ErrorCode);
