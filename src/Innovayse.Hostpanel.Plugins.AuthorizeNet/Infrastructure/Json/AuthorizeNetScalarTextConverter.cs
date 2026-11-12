using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

/// <summary>
/// Reads a JSON value that Authorize.Net writes as text in one answer and as a number in another (an amount, an id)
/// into
/// its text, exactly as written. A number is never passed through a floating point type, so no digit is lost or
/// rounded.
/// </summary>
internal sealed class AuthorizeNetScalarTextConverter : JsonConverter<string>
{
    /// <summary>Reads a text or a number as text.</summary>
    /// <param name="reader">The reader, on the value.</param>
    /// <param name="typeToConvert">The type being read, always string.</param>
    /// <param name="options">The serializer options.</param>
    /// <returns>The text of the value.</returns>
    /// <exception cref="JsonException">The value is neither a text nor a number.</exception>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return reader.GetString();
            case JsonTokenType.Number:
                using (var number = JsonDocument.ParseValue(ref reader))
                {
                    return number.RootElement.GetRawText();
                }

            default:
                throw new JsonException("A text or a number was expected.");
        }
    }

    /// <summary>Writes the text; the plugin only reads Authorize.Net's answers, so this is never used to build a
    /// request.</summary>
    /// <param name="writer">The writer.</param>
    /// <param name="value">The text.</param>
    /// <param name="options">The serializer options.</param>
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value);
    }
}
