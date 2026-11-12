using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The card of a transaction as Authorize.Net reports it, already masked by Authorize.Net.</summary>
/// <param name="CardNumber">The masked card number, for example <c>XXXX1111</c>; only its last four digits are
/// used.</param>
internal sealed record AuthorizeNetCreditCardWire([property: JsonPropertyName("cardNumber")] string? CardNumber);
