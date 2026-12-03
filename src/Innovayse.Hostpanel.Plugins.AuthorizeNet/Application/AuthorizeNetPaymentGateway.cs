using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>
/// Authorize.Net payment gateway plugin. A payment is one transaction the payer makes on Authorize.Net's Accept Hosted
/// payment page, which the payer opens with a form POST of the form token; the plugin reads its state when the host
/// asks for the status and refunds it on request. Payments settle only through
/// <see cref="GetStatusAsync(string, CancellationToken)"/>, which the host polls and which always reads Authorize.Net's
/// own state. The webhook (<see cref="IPluginEndpoints"/>) is only a hint that asks the host to make that read sooner
/// and never settles anything. Cards the payer chose to save on the payment page, or that were saved before, are kept
/// in the customer profile at Authorize.Net (<see cref="IStoredCredentialPlugin"/>) and charged without the payer
/// present.
/// Configured from the admin Integrations page through the <c>integration:authorizenet:*</c> settings.
/// </summary>
public sealed class AuthorizeNetPaymentGateway
    : PaymentGatewayBase, IPaymentPlugin, IStoredCredentialPlugin, IPluginStatus, IPluginEndpoints
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "authorizenet";

    /// <summary>The <c>mode</c> setting value that selects the sandbox.</summary>
    private const string SandboxModeName = "sandbox";

    /// <summary>The <c>mode</c> setting value that selects the production environment.</summary>
    private const string ProductionModeName = "production";

    /// <summary>Structured logger, also passed through to the API client.</summary>
    private readonly ILogger<AuthorizeNetPaymentGateway> _logger;

    /// <summary>HTTP client used for every call to Authorize.Net.</summary>
    private readonly HttpClient _http;

    /// <summary>The clock the client computes the settled batch range and its deadlines from.</summary>
    private readonly TimeProvider _time;

    /// <summary>The captured transaction of each payment, kept in the plugin store.</summary>
    private readonly AuthorizeNetTransactionLedger _ledger;

    /// <summary>Initializes the gateway; called by the plugin activator through its public constructor.</summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    /// <param name="store">The plugin-wide store the host provides.</param>
    public AuthorizeNetPaymentGateway(
        IConfiguration configuration,
        ILogger<AuthorizeNetPaymentGateway> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), store, TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the
    /// activator only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for
    /// injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Authorize.Net calls.</param>
    /// <param name="store">The plugin-wide store.</param>
    /// <param name="time">The clock the settled batch range and the deadlines are computed from.</param>
    internal AuthorizeNetPaymentGateway(
        IConfiguration configuration,
        ILogger<AuthorizeNetPaymentGateway> logger,
        HttpClient httpClient,
        IPluginStore store,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
        _ledger = new AuthorizeNetTransactionLedger(store);
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <remarks>
    /// The order number becomes the invoice number of the transaction and is the gateway order id, so it must be one
    /// to twenty letters, digits, dots, hyphens or underscores. The session is a form post: Accept Hosted opens its
    /// payment page with a POST that carries the form token as the <c>token</c> field.
    /// </remarks>
    /// <exception cref="ArgumentException">The order number or the return address is not usable.</exception>
    /// <exception cref="InvalidOperationException">A setting is missing or not understood.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        if (!AuthorizeNetReferences.IsValidReference(instruction.OrderNumber))
        {
            throw new ArgumentException(
                "The order number must be one to twenty letters, digits, dots, hyphens or underscores.",
                nameof(instruction));
        }

        // https only: the payer is sent back to this address, so it must not travel in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var mode = ConfiguredMode();
        var token = await CreateClient(mode).CreateHostedPageTokenAsync(instruction, ConfiguredCurrency(), ct);
        var form = AuthorizeNetHostedPages.FormFor(mode, token);
        return new PaymentSession(instruction.OrderNumber, form.Action, form);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Authorize.Net makes a transaction only when the payer submits the payment form, so a payment nobody has paid
    /// yet has no transaction to find. That is reported as pending, never as declined.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is not a payment reference.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing, or the transactions found cannot be told apart safely.
    /// </exception>
    /// <exception cref="Infrastructure.Exceptions.AuthorizeNetApiException">
    /// Authorize.Net refused a call, or could not be reached.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        var reference = RequireReference(gatewayOrderId);
        var currency = ConfiguredCurrency();
        var client = CreateClient();

        var known = await _ledger.FindAsync(reference, ct);
        var transactionId = known;
        if (transactionId is null)
        {
            var match = AuthorizeNetMatches.Choose(await client.FindTransactionsAsync(reference, ct), reference);
            if (match.Kind != AuthorizeNetStatusKind.Paid || match.TransactionId is not { } captured)
            {
                var state = match.Kind == AuthorizeNetStatusKind.Declined
                    ? GatewayPaymentState.Declined
                    : GatewayPaymentState.Pending;
                return new GatewayPaymentStatus(state, null, match.RawStatus);
            }

            transactionId = captured;
        }

        var transaction = await client.GetTransactionAsync(transactionId, ct);
        var status = AuthorizeNetStatusMapper.Map(transaction, transactionId, reference, currency, _logger);
        if (status.State == GatewayPaymentState.Paid)
        {
            if (known is null)
            {
                await _ledger.RememberAsync(reference, transactionId, ct);
            }

            return status with { SavedMethod = await FindSavedMethodAsync(client, transaction, ct) };
        }

        return known is not null && await IsReversedAsync(transaction, transactionId, reference, ct)
            ? new GatewayPaymentStatus(GatewayPaymentState.Reversed, null, transaction.Status)
            : status;
    }

    /// <summary>
    /// Tells whether a payment the plugin reported paid was taken back since: Authorize.Net voided it, the bank
    /// returned it or its settlement failed. A void the host itself asked for as a refund is not a reversal.
    /// </summary>
    /// <param name="transaction">The transaction as Authorize.Net reports it now.</param>
    /// <param name="transactionId">The transaction id that was asked about.</param>
    /// <param name="reference">The payment reference the transaction must belong to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the answer is for the payment and says it was taken back.</returns>
    private async Task<bool> IsReversedAsync(
        AuthorizeNetTransaction transaction, string transactionId, string reference, CancellationToken ct)
    {
        return transaction.IsFor(transactionId, reference)
            && AuthorizeNetStatuses.IsReversal(transaction.Status)
            && !await _ledger.WasVoidedByRefundAsync(reference, ct);
    }

    /// <summary>
    /// Reads the card a paid payment saved to the customer profile, so the host can charge it later. A payment that
    /// saved nothing, or a profile that cannot be read now, gives none: the payment is paid either way and the card
    /// is listed again by <see cref="ListMethodsAsync"/>.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="transaction">The paid transaction.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved card, or <see langword="null"/>.</returns>
    private async Task<SavedMethod?> FindSavedMethodAsync(
        IAuthorizeNetApi client, AuthorizeNetTransaction transaction, CancellationToken ct)
    {
        if (transaction.CustomerProfileId is not { } customerProfileId
            || transaction.PaymentProfileId is not { } paymentProfileId
            || !AuthorizeNetReferences.IsValidProfileId(customerProfileId)
            || !AuthorizeNetReferences.IsValidProfileId(paymentProfileId))
        {
            return null;
        }

        try
        {
            var card = (await client.GetPaymentProfilesAsync(customerProfileId, ct))
                .FirstOrDefault(p => p.PaymentProfileId == paymentProfileId);
            return card is null
                ? null
                : new SavedMethod(card.PaymentProfileId, card.CardType, card.CardLastFour, 0, 0, card.IsDefault);
        }
        catch (AuthorizeNetApiException ex)
        {
            _logger.LogWarning(
                "The card saved by a payment could not be read ({Kind}, {Code})", ex.Kind, ex.Code);
            return null;
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so every call gets a fresh one: two refunds of the same amount are both
    /// legitimate. The host calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return RefundAsync(new RefundInstruction(gatewayOrderId, amountMinor, Guid.NewGuid().ToString("N"), 0), ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Authorize.Net has no idempotency key. The host's <see cref="RefundInstruction.RefundId"/> is digested into the
    /// invoice number the refund is stamped with, and every call first looks that invoice number up among the
    /// unsettled transactions and the batches of the last thirty days; a refund found there is the answer of a retry
    /// and nothing is sent. A lookup that fails sends nothing. A settled payment is refunded, and only when it was
    /// paid by card. A payment that is captured but not settled yet cannot be refunded in part, but a full refund of
    /// it is a void, which cancels it before the payer is charged; a payment found already voided answers a retry of
    /// that void.
    /// </remarks>
    /// <exception cref="ArgumentException">The refund id or the gateway order id is not usable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is not above zero, or the already refunded amount is negative.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing, the payment is not paid, has not settled, was not paid by card, cannot be told apart from
    /// another transaction, or would be refunded for more than it holds.
    /// </exception>
    /// <exception cref="Infrastructure.Exceptions.AuthorizeNetApiException">
    /// Authorize.Net refused a call or the refund, or could not be reached.
    /// </exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        // A blank id would protect nothing and match every refund that carries no id, so it is refused before any call.
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instruction), instruction.AmountMinor, "A refund amount must be positive.");
        }

        var reference = RequireReference(instruction.GatewayOrderId);
        var currency = ConfiguredCurrency();
        var client = CreateClient();
        var refundReference = AuthorizeNetReferences.ForRefund(instruction.RefundId);

        var earlier = await FindEarlierRefundAsync(client, refundReference, ct);
        if (earlier is not null)
        {
            return earlier;
        }

        var transactionId = await FindCapturedTransactionAsync(client, reference, instruction.TransactionId, ct);
        var payment = await client.GetTransactionAsync(transactionId, ct);
        if (!payment.IsFor(transactionId, reference))
        {
            throw new InvalidOperationException(
                "Authorize.Net: the answer is not for the payment that was asked for, so it cannot be refunded.");
        }

        var paidMinor = AuthorizeNetCurrencies.ToMinor(payment.Amount, currency)
            ?? throw new InvalidOperationException(
                "Authorize.Net: the amount of the payment cannot be read, so it cannot be refunded.");

        // Subtracting keeps the check free of overflow: both amounts are known to be at least zero.
        if (paidMinor - instruction.AlreadyRefundedMinor < instruction.AmountMinor)
        {
            throw new InvalidOperationException(
                "Authorize.Net: the refund would be more than the payment still holds.");
        }

        var fullRefund = instruction.AlreadyRefundedMinor == 0 && instruction.AmountMinor == paidMinor;
        switch (AuthorizeNetStatuses.Parse(payment.Status))
        {
            case AuthorizeNetTransactionStatus.Voided when fullRefund:
                // A void that went through earlier: the retry gets the same answer and nothing is sent.
                return transactionId;
            case AuthorizeNetTransactionStatus.CapturedPendingSettlement when fullRefund:
                // Marked first: the void is the host's own refund, which a later status read must not report as the
                // payment being taken back.
                await _ledger.MarkVoidedByRefundAsync(reference, ct);
                return await client.VoidAsync(transactionId, ct);
            case AuthorizeNetTransactionStatus.SettledSuccessfully:
                break;
            default:
                throw new InvalidOperationException(
                    "Authorize.Net: the payment has not settled yet, so only a full refund can be made until it does.");
        }

        var cardLastFour = payment.CardLastFour
            ?? throw new InvalidOperationException(
                "Authorize.Net: the payment was not paid by card, so this plugin cannot refund it.");
        return await client.RefundAsync(
            transactionId, cardLastFour, currency, instruction.AmountMinor, refundReference, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The customer reference is the id of the customer profile (<c>createCustomerProfileRequest</c>); a client that
    /// has one already gets it back.
    /// </remarks>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(
        CredentialCustomerContext context, CancellationToken ct)
    {
        return await StoredCards().EnsureCustomerAsync(context, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Not supported yet. The page where the payer enters a card on its own (<c>getHostedProfilePageRequest</c>) opens
    /// with a form POST of a token, and <see cref="SaveMethodSession"/> can only describe a redirect or an embedded
    /// token (innovayse/hostpanel-sdk#95). A card is saved while the payer pays, through
    /// <see cref="PaymentInstruction.SavePaymentMethod"/>, which is reported in the paid status.
    /// </remarks>
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task<SaveMethodSession> BeginSaveMethodAsync(SaveMethodContext context, CancellationToken ct)
    {
        throw new NotSupportedException(
            "Authorize.Net: a card is saved while the payer pays an invoice; it cannot be added on its own yet.");
    }

    /// <inheritdoc/>
    /// <remarks>No session is ever begun, so every session id is an abandoned one and answers that nothing was
    /// saved.</remarks>
    public Task<SavedMethodResult> CompleteSaveMethodAsync(string sessionId, CancellationToken ct)
    {
        return Task.FromResult(new SavedMethodResult(false, null));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A charge the merchant starts on a card kept in the customer profile, flagged as a subsequent authorization
    /// (<c>processingOptions.isSubsequentAuth</c>) because the payer is not present. A retry with the same key is found
    /// by the invoice number the charge is stamped with and sends nothing.
    /// </remarks>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        return await StoredCards().ChargeAsync(instruction, ct);
    }

    /// <inheritdoc/>
    public async Task<StoredChargeLookup> FindChargeAsync(
        string customerRef, string idempotencyKey, CancellationToken ct)
    {
        return await StoredCards().FindChargeAsync(customerRef, idempotencyKey, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        return await StoredCards().ListMethodsAsync(customerRef, ct);
    }

    /// <inheritdoc/>
    public async Task SetDefaultMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await StoredCards().SetDefaultAsync(customerRef, methodRef, ct);
    }

    /// <inheritdoc/>
    public async Task RemoveMethodAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        await StoredCards().RemoveAsync(customerRef, methodRef, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Answers the Authorize.Net webhook (<see cref="AuthorizeNetWebhookEndpoint"/>). The Signature Key of the current
    /// mode is read per call, since the administrator may change it while the plugin is loaded. A delivery that
    /// names a transaction the plugin cannot read right now is answered with 503, so Authorize.Net delivers it again.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var endpoint = new AuthorizeNetWebhookEndpoint(ConfiguredSignatureKey(), CreateClient, _logger);
        try
        {
            return await endpoint.HandleAsync(call, ct);
        }
        catch (AuthorizeNetApiException ex)
        {
            _logger.LogWarning(
                "An Authorize.Net webhook could not be acted on: the transaction could not be read ({Kind}, {Code})",
                ex.Kind,
                ex.Code);
            return AuthorizeNetWebhookEndpoint.Unavailable();
        }
        catch (InvalidOperationException)
        {
            _logger.LogWarning("An Authorize.Net webhook could not be acted on: the credentials are not usable");
            return AuthorizeNetWebhookEndpoint.Unavailable();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the admin's Test Connection button: it reads the merchant account with the saved credentials,
    /// so a wrong login or key shows as unavailable. A setting that is missing or not understood is unavailable too.
    /// The detail names a setting or a currency and never a credential or a vendor text.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        AuthorizeNetMode mode;
        AuthorizeNetCurrency currency;
        IAuthorizeNetApi client;
        try
        {
            mode = ConfiguredMode();
            currency = ConfiguredCurrency();
            client = CreateClient(mode);
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        try
        {
            return AuthorizeNetConnectionReports.For(mode, currency, await client.GetMerchantDetailsAsync(ct));
        }
        catch (AuthorizeNetApiException ex) when (ex.Refusal == AuthorizeNetRefusal.Credentials)
        {
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Authorize.Net refused the credentials for the {mode} environment.");
        }
        catch (AuthorizeNetApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"Authorize.Net could not be asked: {ex.Message}");
        }
    }

    /// <summary>
    /// Looks for a refund already made under the reference of the host's refund id, which is the answer of a retry.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="refundReference">The invoice number the refund is stamped with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction id of the earlier refund, or <see langword="null"/> when none was made.</returns>
    private static async Task<string?> FindEarlierRefundAsync(
        IAuthorizeNetApi client, string refundReference, CancellationToken ct)
    {
        var found = await client.FindTransactionsAsync(refundReference, ct);
        return found.FirstOrDefault(t =>
            string.Equals(t.InvoiceNumber, refundReference, StringComparison.Ordinal)
            && AuthorizeNetStatuses.Classify(t.Status) == AuthorizeNetStatusKind.Refund
            && AuthorizeNetReferences.IsValidTransactionId(t.TransactionId))?.TransactionId;
    }

    /// <summary>
    /// Finds the captured transaction of a payment: the id the host kept from the paid status when it is a
    /// transaction id, else the plugin store, else the transaction lists. Whichever way the id is found, the caller
    /// reads the transaction and checks that it belongs to the payment, so a wrong id never refunds another order.
    /// </summary>
    /// <param name="client">The client to ask with.</param>
    /// <param name="reference">The payment reference.</param>
    /// <param name="hostTransactionId">The transaction id the host holds for the payment, or
    /// <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction id.</returns>
    /// <exception cref="InvalidOperationException">The payment has no captured transaction, or has several.</exception>
    private async Task<string> FindCapturedTransactionAsync(
        IAuthorizeNetApi client, string reference, string? hostTransactionId, CancellationToken ct)
    {
        if (hostTransactionId is not null && AuthorizeNetReferences.IsValidTransactionId(hostTransactionId))
        {
            return hostTransactionId;
        }

        var known = await _ledger.FindAsync(reference, ct);
        if (known is not null)
        {
            return known;
        }

        var match = AuthorizeNetMatches.Choose(await client.FindTransactionsAsync(reference, ct), reference);
        return match.Kind == AuthorizeNetStatusKind.Paid && match.TransactionId is { } captured
            ? captured
            : throw new InvalidOperationException("Authorize.Net: the payment is not paid, so it cannot be refunded.");
    }

    /// <summary>Checks that a gateway order id is a payment reference this plugin could have issued.</summary>
    /// <param name="gatewayOrderId">The gateway order id the host passes back.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is not a payment reference.</exception>
    private static string RequireReference(string gatewayOrderId)
    {
        return AuthorizeNetReferences.IsValidReference(gatewayOrderId)
            ? gatewayOrderId
            : throw new ArgumentException(
                "The gateway order id is not a payment reference of this plugin.", nameof(gatewayOrderId));
    }

    /// <summary>Gets the stored cards of the plugin's current mode and currency.</summary>
    /// <returns>The stored cards.</returns>
    /// <exception cref="InvalidOperationException">A setting is missing or not understood.</exception>
    private AuthorizeNetStoredCards StoredCards()
    {
        return new AuthorizeNetStoredCards(CreateClient(), ConfiguredCurrency());
    }

    /// <summary>Gets the low-level client for the plugin's current mode.</summary>
    /// <returns>A configured <see cref="IAuthorizeNetApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The mode setting is not understood, or the credentials of the mode are missing.
    /// </exception>
    private IAuthorizeNetApi CreateClient()
    {
        return CreateClient(ConfiguredMode());
    }

    /// <summary>
    /// Gets the low-level client for one mode. It holds no state beyond the credentials, so it is built per call and a
    /// changed setting takes effect at once. This is the only place a client is built, and it reads the credentials of
    /// the mode and of no other, so a sandbox call can never carry production credentials.
    /// </summary>
    /// <param name="mode">The mode whose credentials authorise the calls.</param>
    /// <returns>A configured <see cref="IAuthorizeNetApi"/>.</returns>
    /// <exception cref="InvalidOperationException">The credentials of the mode are missing.</exception>
    private IAuthorizeNetApi CreateClient(AuthorizeNetMode mode)
    {
        var (loginSetting, keySetting) = mode == AuthorizeNetMode.Sandbox
            ? (AuthorizeNetConfigKeys.SandboxLoginId, AuthorizeNetConfigKeys.SandboxTransactionKey)
            : (AuthorizeNetConfigKeys.ProductionLoginId, AuthorizeNetConfigKeys.ProductionTransactionKey);
        var credentials = new AuthorizeNetCredentials(RequiredSetting(loginSetting), RequiredSetting(keySetting));
        return new AuthorizeNetApiClient(_http, mode, credentials, _time, _logger);
    }

    /// <summary>Reads the Signature Key of the current mode, which verifies the webhook.</summary>
    /// <returns>The trimmed key, or <see langword="null"/> when the mode is not understood or no key is
    /// saved.</returns>
    private string? ConfiguredSignatureKey()
    {
        AuthorizeNetMode mode;
        try
        {
            mode = ConfiguredMode();
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        var setting = mode == AuthorizeNetMode.Sandbox
            ? AuthorizeNetConfigKeys.SandboxSignatureKey
            : AuthorizeNetConfigKeys.ProductionSignatureKey;
        var value = GetConfig(setting)?.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    /// <summary>Reads a setting that must be filled in, without the spaces a pasted value often carries.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The trimmed value.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting is empty; the message names the setting, never a value.
    /// </exception>
    private string RequiredSetting(string key)
    {
        var value = GetConfig(key)?.Trim();
        return string.IsNullOrEmpty(value)
            ? throw new InvalidOperationException($"Authorize.Net: '{key}' setting is required.")
            : value;
    }

    /// <summary>
    /// Reads the <c>mode</c> setting. An empty or unknown one is refused, so a half-configured plugin never guesses an
    /// environment.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than <c>sandbox</c> or <c>production</c>.
    /// </exception>
    private AuthorizeNetMode ConfiguredMode()
    {
        return GetConfig(AuthorizeNetConfigKeys.Mode)?.Trim().ToLowerInvariant() switch
        {
            SandboxModeName => AuthorizeNetMode.Sandbox,
            ProductionModeName => AuthorizeNetMode.Production,
            _ => throw new InvalidOperationException(
                $"Authorize.Net: the '{AuthorizeNetConfigKeys.Mode}' setting must be "
                + $"'{SandboxModeName}' or '{ProductionModeName}'."),
        };
    }

    /// <summary>Reads the <c>currency</c> setting. An empty one is refused like a wrong one, so a half-configured
    /// plugin never charges in a currency nobody chose.</summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting is empty or names a currency Authorize.Net does not charge in.
    /// </exception>
    private AuthorizeNetCurrency ConfiguredCurrency()
    {
        var alpha = RequiredSetting(AuthorizeNetConfigKeys.Currency);
        return AuthorizeNetCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException(
                $"Authorize.Net: '{alpha}' is not a currency Authorize.Net charges in.");
    }
}
