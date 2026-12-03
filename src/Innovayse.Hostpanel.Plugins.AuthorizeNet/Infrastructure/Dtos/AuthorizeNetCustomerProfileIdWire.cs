using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>createCustomerProfileRequest</c>. A refusal because the customer exists already still
/// names the existing profile.</summary>
/// <param name="CustomerProfileId">The id of the profile that was created, or of the one that exists already.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetCustomerProfileIdWire(
    [property: JsonPropertyName("customerProfileId"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? CustomerProfileId,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null);
