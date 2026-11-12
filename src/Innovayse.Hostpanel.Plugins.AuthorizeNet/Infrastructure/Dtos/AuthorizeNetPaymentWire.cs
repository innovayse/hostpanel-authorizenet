using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The payment method of a transaction as Authorize.Net reports it.</summary>
/// <param name="CreditCard">The card, or <see langword="null"/> when the payment was not made by card.</param>
internal sealed record AuthorizeNetPaymentWire(
    [property: JsonPropertyName("creditCard")] AuthorizeNetCreditCardWire? CreditCard);
