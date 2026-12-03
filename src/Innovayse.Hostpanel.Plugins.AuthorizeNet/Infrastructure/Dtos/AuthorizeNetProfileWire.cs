using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The customer profile and payment profile a transaction used, inside its details.</summary>
/// <param name="CustomerProfileId">The id of the customer profile.</param>
/// <param name="CustomerPaymentProfileId">The id of the payment profile.</param>
internal sealed record AuthorizeNetProfileWire(
    [property: JsonPropertyName("customerProfileId"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? CustomerProfileId,
    [property: JsonPropertyName("customerPaymentProfileId"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? CustomerPaymentProfileId = null);
