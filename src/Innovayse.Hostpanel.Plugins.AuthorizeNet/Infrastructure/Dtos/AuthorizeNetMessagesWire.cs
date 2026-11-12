using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The <c>messages</c> block every answer of Authorize.Net carries.</summary>
/// <param name="ResultCode">The result, <c>Ok</c> or <c>Error</c>.</param>
/// <param name="Message">The messages of the answer; the first one names the reason of a failure.</param>
internal sealed record AuthorizeNetMessagesWire(
    [property: JsonPropertyName("resultCode")] string? ResultCode,
    [property: JsonPropertyName("message")] IReadOnlyList<AuthorizeNetMessageWire>? Message = null)
{
    /// <summary>The result code of a successful answer.</summary>
    private const string OkResult = "Ok";

    /// <summary>Gets a value indicating whether Authorize.Net says the call succeeded.</summary>
    public bool IsOk => string.Equals(ResultCode, OkResult, StringComparison.Ordinal);

    /// <summary>
    /// Gets the code of the first message as Authorize.Net wrote it. It is only ever repeated after the table of
    /// documented codes has recognised it.
    /// </summary>
    public string? FirstCode => Message?.FirstOrDefault()?.Code;
}
