using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>An answer that carries nothing but the <c>messages</c> block, such as the answer to a deletion.</summary>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetMessagesOnlyWire(
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages);
