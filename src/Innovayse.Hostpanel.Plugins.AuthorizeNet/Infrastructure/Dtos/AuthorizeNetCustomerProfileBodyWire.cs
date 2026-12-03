using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The customer profile inside the answer to <c>getCustomerProfileRequest</c>.</summary>
/// <param name="PaymentProfiles">The payment profiles of the customer; absent when it has none.</param>
internal sealed record AuthorizeNetCustomerProfileBodyWire(
    [property: JsonPropertyName("paymentProfiles")] IReadOnlyList<AuthorizeNetPaymentProfileWire>? PaymentProfiles);
