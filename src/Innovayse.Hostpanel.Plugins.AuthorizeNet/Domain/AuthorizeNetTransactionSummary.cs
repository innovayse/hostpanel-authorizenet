namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>One line of a transaction list, free of any wire format.</summary>
/// <param name="TransactionId">The transaction id Authorize.Net assigned, or <see langword="null"/> when the line has
/// none.</param>
/// <param name="InvoiceNumber">The invoice number the transaction was made under, or <see langword="null"/> when it has
/// none.</param>
/// <param name="Status">The transaction status word exactly as Authorize.Net wrote it, for example
/// <c>capturedPendingSettlement</c>.</param>
internal sealed record AuthorizeNetTransactionSummary(string? TransactionId, string? InvoiceNumber, string? Status);
