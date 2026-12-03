using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The card of a transaction as Authorize.Net reports it, already masked by Authorize.Net.</summary>
/// <param name="CardNumber">The masked card number, for example <c>XXXX1111</c>; only its last four digits are
/// used.</param>
/// <param name="CardType">The card brand as Authorize.Net names it, for example <c>Visa</c>; present only in the
/// answers that carry it.</param>
internal sealed record AuthorizeNetCreditCardWire(
    [property: JsonPropertyName("cardNumber")] string? CardNumber,
    [property: JsonPropertyName("cardType")] string? CardType = null);
