using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>One line of a transaction list.</summary>
/// <param name="TransId">The transaction id Authorize.Net assigned.</param>
/// <param name="TransactionStatus">The status word, for example <c>capturedPendingSettlement</c>.</param>
/// <param name="InvoiceNumber">The invoice number the transaction was made under; absent when it has none.</param>
internal sealed record AuthorizeNetTransactionSummaryWire(
    [property: JsonPropertyName("transId"), JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? TransId,
    [property: JsonPropertyName("transactionStatus")] string? TransactionStatus,
    [property: JsonPropertyName("invoiceNumber")] string? InvoiceNumber = null)
{
    /// <summary>Converts the wire line into the plugin's own summary.</summary>
    /// <returns>The summary.</returns>
    public AuthorizeNetTransactionSummary ToDomain()
    {
        return new AuthorizeNetTransactionSummary(TransId, InvoiceNumber, TransactionStatus);
    }
}
