using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>
/// One message of an answer. Authorize.Net also writes a free-text <c>text</c>; it is deliberately not read, because it
/// can
/// repeat what was sent.
/// </summary>
/// <param name="Code">The message code, for example <c>I00001</c> for success or <c>E00007</c> for a failed
/// sign-in.</param>
internal sealed record AuthorizeNetMessageWire([property: JsonPropertyName("code")] string? Code);
