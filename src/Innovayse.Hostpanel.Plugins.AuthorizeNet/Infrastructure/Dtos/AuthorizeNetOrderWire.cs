using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The order block of a transaction as Authorize.Net reports it.</summary>
/// <param name="InvoiceNumber">The invoice number the transaction was made under, which is the payment reference of
/// this plugin.</param>
internal sealed record AuthorizeNetOrderWire([property: JsonPropertyName("invoiceNumber")] string? InvoiceNumber);
