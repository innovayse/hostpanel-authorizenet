using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application.Interfaces;

/// <summary>The calls this plugin makes to Authorize.Net. The application layer depends on this port, never on the HTTP
/// client behind it.</summary>
internal interface IAuthorizeNetApi
{
    /// <summary>Asks for the form token of the Accept Hosted payment page
    /// (<c>getHostedPaymentPageRequest</c>).</summary>
    /// <param name="instruction">The payment to start; its order number becomes the invoice number of the transaction
    /// the payer makes.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The form token, which is valid for fifteen minutes.</returns>
    Task<string> CreateHostedPageTokenAsync(
        PaymentInstruction instruction, AuthorizeNetCurrency currency, CancellationToken ct);

    /// <summary>
    /// Finds the transactions made under an invoice number, among the unsettled ones and the batches settled in the
    /// last
    /// thirty days. Authorize.Net has no search by invoice number, so the lists are read page by page.
    /// </summary>
    /// <param name="invoiceNumber">The invoice number to look for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Every transaction found under the invoice number; empty when there is none.</returns>
    Task<IReadOnlyList<AuthorizeNetTransactionSummary>> FindTransactionsAsync(
        string invoiceNumber, CancellationToken ct);

    /// <summary>Reads one transaction (<c>getTransactionDetailsRequest</c>).</summary>
    /// <param name="transactionId">The transaction id Authorize.Net assigned.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction.</returns>
    Task<AuthorizeNetTransaction> GetTransactionAsync(string transactionId, CancellationToken ct);

    /// <summary>Refunds a settled card payment, fully or partly (<c>refundTransaction</c>).</summary>
    /// <param name="transactionId">The transaction id of the settled payment.</param>
    /// <param name="cardLastFour">The last four digits of the card the payment was made with.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="refundReference">The invoice number the refund is stamped with, so a retry can find it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction id of the refund.</returns>
    Task<string> RefundAsync(
        string transactionId,
        string cardLastFour,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string refundReference,
        CancellationToken ct);

    /// <summary>Cancels an unsettled card payment so the payer is never charged (<c>voidTransaction</c>).</summary>
    /// <param name="transactionId">The transaction id of the unsettled payment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reference of the void, which is the id of the transaction it cancelled.</returns>
    Task<string> VoidAsync(string transactionId, CancellationToken ct);

    /// <summary>Reads the merchant account (<c>getMerchantDetailsRequest</c>): its mode and its currencies.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The merchant details.</returns>
    Task<AuthorizeNetMerchantDetails> GetMerchantDetailsAsync(CancellationToken ct);
}
