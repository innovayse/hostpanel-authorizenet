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

    /// <summary>
    /// Finds or creates the customer profile of a client (<c>createCustomerProfileRequest</c>). A client whose
    /// profile exists already gets that profile back, so the call is safe to repeat.
    /// </summary>
    /// <param name="merchantCustomerId">The merchant customer id that names the client; it is what makes a repeated
    /// call find the same profile.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/> when none is known.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer profile id.</returns>
    Task<string> EnsureCustomerProfileAsync(string merchantCustomerId, string? email, CancellationToken ct);

    /// <summary>Reads the cards of a customer profile (<c>getCustomerProfileRequest</c>).</summary>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The payment profiles that hold a card; empty when there is none.</returns>
    Task<IReadOnlyList<AuthorizeNetPaymentProfile>> GetPaymentProfilesAsync(
        string customerProfileId, CancellationToken ct);

    /// <summary>Makes a payment profile the default of its customer (<c>updateCustomerPaymentProfileRequest</c>).
    /// </summary>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="profile">The payment profile to make the default.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when Authorize.Net has made it the default.</returns>
    Task MakeDefaultAsync(string customerProfileId, AuthorizeNetPaymentProfile profile, CancellationToken ct);

    /// <summary>Deletes a payment profile (<c>deleteCustomerPaymentProfileRequest</c>).</summary>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="paymentProfileId">The payment profile to delete.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the profile is deleted.</returns>
    Task DeletePaymentProfileAsync(string customerProfileId, string paymentProfileId, CancellationToken ct);

    /// <summary>Charges a stored card (<c>createTransactionRequest</c> with a customer profile).</summary>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="paymentProfileId">The payment profile to charge.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="amountMinor">The amount to charge, in minor units.</param>
    /// <param name="chargeReference">The invoice number the charge is stamped with, so a retry can find it.</param>
    /// <param name="description">What the charge is for, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge ended.</returns>
    Task<AuthorizeNetCharge> ChargeProfileAsync(
        string customerProfileId,
        string paymentProfileId,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string chargeReference,
        string? description,
        CancellationToken ct);
}
