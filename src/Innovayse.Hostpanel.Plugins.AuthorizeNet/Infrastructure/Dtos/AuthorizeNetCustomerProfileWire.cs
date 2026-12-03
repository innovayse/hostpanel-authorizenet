using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getCustomerProfileRequest</c>.</summary>
/// <param name="Profile">The customer profile with its payment profiles.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetCustomerProfileWire(
    [property: JsonPropertyName("profile")] AuthorizeNetCustomerProfileBodyWire? Profile,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
