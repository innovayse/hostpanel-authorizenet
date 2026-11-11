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

    /// <summary>The longest message code this plugin repeats in an exception or a log line.</summary>
    private const int MaxCodeLength = 12;

    /// <summary>Gets a value indicating whether Authorize.Net says the call succeeded.</summary>
    public bool IsOk => string.Equals(ResultCode, OkResult, StringComparison.Ordinal);

    /// <summary>Gets the code of the first message, kept only when <see cref="SafeCode"/> accepts it.</summary>
    public string? FirstCode => SafeCode(Message?.FirstOrDefault()?.Code);

    /// <summary>
    /// Keeps a message code only when it is a short run of letters and digits such as <c>E00007</c>, so nothing else an answer
    /// carries can reach an exception message or a log line.
    /// </summary>
    /// <param name="code">The code as Authorize.Net wrote it; may be <see langword="null"/>.</param>
    /// <returns>The code, or <see langword="null"/> when it is missing or is not of that shape.</returns>
    public static string? SafeCode(string? code)
    {
        return code is { Length: > 0 and <= MaxCodeLength } && code.All(char.IsAsciiLetterOrDigit) ? code : null;
    }
}
