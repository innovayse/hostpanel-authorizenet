using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>Turns an Authorize.Net transaction into the status the host understands.</summary>
internal static class AuthorizeNetStatusMapper
{
    /// <summary>
    /// Maps a transaction. A payment is paid only when Authorize.Net says it was captured and the answer checks out: it
    /// is
    /// the transaction that was asked for, made under the payment's reference, with an amount that reads exactly and is
    /// above
    /// zero, in the currency this plugin charges in. Otherwise it is pending, which credits nothing, so a half-readable
    /// answer
    /// never pays an invoice. A refused, voided or lapsed transaction is declined, and everything else is pending.
    /// </summary>
    /// <param name="transaction">The transaction as Authorize.Net reports it.</param>
    /// <param name="requestedTransactionId">The transaction id that was asked about.</param>
    /// <param name="reference">The payment reference the transaction must belong to.</param>
    /// <param name="currency">The currency this plugin charges in, which the transaction details do not repeat.</param>
    /// <param name="logger">Logger for the warning written when a captured answer does not check out.</param>
    /// <returns>The mapped status, with the transaction id as transaction id and the amount when paid.</returns>
    public static GatewayPaymentStatus Map(
        AuthorizeNetTransaction transaction,
        string requestedTransactionId,
        string reference,
        AuthorizeNetCurrency currency,
        ILogger logger)
    {
        switch (AuthorizeNetStatuses.Classify(transaction.Status))
        {
            case AuthorizeNetStatusKind.Paid:
                return MapPaid(transaction, requestedTransactionId, reference, currency, logger);
            case AuthorizeNetStatusKind.Declined:
                return new GatewayPaymentStatus(GatewayPaymentState.Declined, null, transaction.Status);
            default:
                return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, transaction.Status);
        }
    }

    /// <summary>Maps a transaction Authorize.Net calls captured, failing closed when the answer does not check
    /// out.</summary>
    /// <param name="transaction">The transaction as Authorize.Net reports it.</param>
    /// <param name="requestedTransactionId">The transaction id that was asked about.</param>
    /// <param name="reference">The payment reference the transaction must belong to.</param>
    /// <param name="currency">The currency this plugin charges in.</param>
    /// <param name="logger">Logger for the warning.</param>
    /// <returns>Paid when the ids and the amount are all good, otherwise pending.</returns>
    private static GatewayPaymentStatus MapPaid(
        AuthorizeNetTransaction transaction,
        string requestedTransactionId,
        string reference,
        AuthorizeNetCurrency currency,
        ILogger logger)
    {
        var amountMinor = AuthorizeNetCurrencies.ToMinor(transaction.Amount, currency);
        if (!transaction.IsFor(requestedTransactionId, reference) || amountMinor is null)
        {
            logger.LogWarning(
                "Authorize.Net transaction {TransactionId} of payment {Reference} reads {Status} but its ids or "
                + "its amount do not check out, so it is reported as pending",
                requestedTransactionId,
                reference,
                transaction.Status);
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, transaction.Status);
        }

        return new GatewayPaymentStatus(
            GatewayPaymentState.Paid, transaction.TransactionId, transaction.Status, amountMinor, currency.Numeric);
    }
}
