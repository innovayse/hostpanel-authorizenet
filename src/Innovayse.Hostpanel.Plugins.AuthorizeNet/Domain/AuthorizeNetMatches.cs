using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// Decides what the transactions found under one payment reference say about the payment. Authorize.Net creates a
/// transaction only when the payer submits the hosted form, so a payer who has not paid yet leaves no trace, which is
/// reported as pending and never as declined.
/// </summary>
internal static class AuthorizeNetMatches
{
    /// <summary>
    /// Reduces the transactions found under a reference to one answer. Transactions made under another invoice number
    /// and
    /// refunds are ignored. A payer may try again after a refusal on the same form, so several refused transactions are
    /// normal, but two captured ones are not, and neither is a captured one without a usable id: those cannot be told
    /// apart safely and are raised.
    /// </summary>
    /// <param name="found">The transactions the lists returned for the reference.</param>
    /// <param name="reference">The payment reference they must have been made under.</param>
    /// <returns>The answer; paid carries the id of the one captured transaction.</returns>
    /// <exception cref="InvalidOperationException">More than one transaction was captured, or a captured one has no
    /// usable id.</exception>
    public static AuthorizeNetMatch Choose(IReadOnlyList<AuthorizeNetTransactionSummary> found, string reference)
    {
        ArgumentNullException.ThrowIfNull(found);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);

        var payments = found
            .Where(t => string.Equals(t.InvoiceNumber, reference, StringComparison.Ordinal))
            .Where(t => AuthorizeNetStatuses.Classify(t.Status) != AuthorizeNetStatusKind.Refund)
            .ToList();

        var captured = payments
            .Where(t => AuthorizeNetStatuses.Classify(t.Status) == AuthorizeNetStatusKind.Paid)
            .ToList();
        if (captured.Any(t => !AuthorizeNetReferences.IsValidTransactionId(t.TransactionId)))
        {
            throw new InvalidOperationException(
                "Authorize.Net: a captured transaction of the payment has no usable transaction id.");
        }

        if (captured.Select(t => t.TransactionId).Distinct().Count() > 1)
        {
            throw new InvalidOperationException(
                "Authorize.Net: more than one captured transaction carries the payment reference, "
                + "so the payment cannot be told apart.");
        }

        if (captured.Count > 0)
        {
            return new AuthorizeNetMatch(AuthorizeNetStatusKind.Paid, captured[0].TransactionId, captured[0].Status);
        }

        var open = payments.FirstOrDefault(
            t => AuthorizeNetStatuses.Classify(t.Status) == AuthorizeNetStatusKind.Pending);
        if (open is not null)
        {
            return new AuthorizeNetMatch(AuthorizeNetStatusKind.Pending, null, open.Status);
        }

        return payments.Count > 0
            ? new AuthorizeNetMatch(AuthorizeNetStatusKind.Declined, null, payments[^1].Status)
            : new AuthorizeNetMatch(AuthorizeNetStatusKind.Pending, null, null);
    }
}
