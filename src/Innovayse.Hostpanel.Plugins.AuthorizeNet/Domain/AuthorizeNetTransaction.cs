namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>A transaction as <c>getTransactionDetailsRequest</c> reports it, free of any wire format.</summary>
/// <param name="TransactionId">The transaction id Authorize.Net assigned, or <see langword="null"/> when the answer has
/// none.</param>
/// <param name="InvoiceNumber">The invoice number the transaction was made under, which is the payment reference this
/// plugin sent.</param>
/// <param name="Status">The transaction status word exactly as Authorize.Net wrote it, for example
/// <c>settledSuccessfully</c>.</param>
/// <param name="Amount">The settled amount as decimal text with a dot, else the authorized amount, or <see
/// langword="null"/> when neither is there.</param>
/// <param name="CardLastFour">The last four digits of the card, or <see langword="null"/> when the payment was not made
/// by card.</param>
/// <param name="CustomerProfileId">The customer profile the payment was made with or saved to, or <see
/// langword="null"/> when it used none.</param>
/// <param name="PaymentProfileId">The payment profile the payment was made with or saved to, or <see
/// langword="null"/> when it used none.</param>
internal sealed record AuthorizeNetTransaction(
    string? TransactionId,
    string? InvoiceNumber,
    string? Status,
    string? Amount,
    string? CardLastFour,
    string? CustomerProfileId = null,
    string? PaymentProfileId = null)
{
    /// <summary>
    /// Tells whether this answer is for the transaction that was asked about and for the payment it must belong to.
    /// Every
    /// use of an answer checks it first, so an answer for another transaction or another payment is never paid or
    /// refunded
    /// in the name of the one asked for.
    /// </summary>
    /// <param name="requestedTransactionId">The transaction id the plugin asked about.</param>
    /// <param name="reference">The payment reference the transaction must have been made under.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that transaction id and that invoice
    /// number.</returns>
    public bool IsFor(string requestedTransactionId, string reference)
    {
        return string.Equals(TransactionId, requestedTransactionId, StringComparison.Ordinal)
            && string.Equals(InvoiceNumber, reference, StringComparison.Ordinal);
    }
}
