using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Infrastructure;

/// <summary>The converter that reads a value Authorize.Net writes as a text in one answer and as a number in
/// another.</summary>
public sealed class AuthorizeNetScalarTextConverterTests
{
    /// <summary>A record with one member read through the converter, as the wire records of the plugin do.</summary>
    /// <param name="Value">The member.</param>
    private sealed record Holder(
        [property: JsonPropertyName("value"), JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? Value);

    /// <summary>Reads a JSON text into the holder.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The holder.</returns>
    private static Holder? Read(string json)
    {
        return JsonSerializer.Deserialize<Holder>(json);
    }

    /// <summary>A text is read as it is written.</summary>
    [Fact]
    public void Read_Text_IsKeptAsWritten()
    {
        Assert.Equal("10.50", Read("{\"value\":\"10.50\"}")?.Value);
    }

    /// <summary>A number is read as the text it was written with, never through a floating point type, so no digit is
    /// lost or rounded.</summary>
    /// <param name="number">The number as written in the JSON.</param>
    [Theory]
    [InlineData("10.50")]
    [InlineData("2149186960")]
    [InlineData("0.1000000000000000055511151231257827")]
    [InlineData("12345678901234567890123")]
    [InlineData("1e2")]
    public void Read_Number_IsKeptAsItsOwnText(string number)
    {
        Assert.Equal(number, Read("{\"value\":" + number + "}")?.Value);
    }

    /// <summary>A null stays null.</summary>
    [Fact]
    public void Read_Null_IsNull()
    {
        Assert.Null(Read("{\"value\":null}")?.Value);
    }

    /// <summary>A value that is neither text nor number is refused.</summary>
    /// <param name="json">The JSON text.</param>
    [Theory]
    [InlineData("{\"value\":true}")]
    [InlineData("{\"value\":{\"a\":1}}")]
    [InlineData("{\"value\":[1]}")]
    public void Read_ObjectArrayOrBoolean_IsRefused(string json)
    {
        Assert.Throws<JsonException>(() => Read(json));
    }

    /// <summary>The converter writes the text, although the plugin never builds a request through it.</summary>
    [Fact]
    public void Write_Text_WritesAString()
    {
        Assert.Equal("{\"value\":\"7\"}", JsonSerializer.Serialize(new Holder("7")));
    }
}
