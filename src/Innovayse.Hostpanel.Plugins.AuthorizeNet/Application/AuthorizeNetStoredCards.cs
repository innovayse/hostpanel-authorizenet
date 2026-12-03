using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>
/// The cards a client keeps at Authorize.Net, in a customer profile of the Customer Information Manager, and the
/// charges the merchant makes on them without the payer present. The customer reference the host holds is the
/// customer profile id and the method reference is the payment profile id, so the host keeps no card data and the
/// plugin keeps no state: every read goes to Authorize.Net.
/// </summary>
internal sealed class AuthorizeNetStoredCards
{
    /// <summary>The client every call goes through.</summary>
    private readonly IAuthorizeNetApi _client;

    /// <summary>The one currency the plugin charges in, whose numeric code a stored charge must carry.</summary>
    private readonly AuthorizeNetCurrency _currency;

    /// <summary>Initializes the stored cards.</summary>
    /// <param name="client">The client every call goes through.</param>
    /// <param name="currency">The one currency the plugin charges in.</param>
    public AuthorizeNetStoredCards(IAuthorizeNetApi client, AuthorizeNetCurrency currency)
    {
        _client = client;
        _currency = currency;
    }

    /// <summary>Finds or creates the customer profile of a client.</summary>
    /// <param name="context">The host's client reference and contact details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer profile id as the customer reference.</returns>
    /// <exception cref="ArgumentException">The client reference is blank.</exception>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(
        CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var merchantCustomerId = AuthorizeNetReferences.ForCustomer(context.ClientReference);
        return new CredentialCustomerResult(
            await _client.EnsureCustomerProfileAsync(merchantCustomerId, context.Email, ct));
    }

    /// <summary>Lists the cards of a customer profile.</summary>
    /// <param name="customerRef">The customer profile id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The cards; empty when the profile does not exist or holds none.</returns>
    /// <exception cref="ArgumentException">The customer reference is not a profile id.</exception>
    public async Task<IReadOnlyList<SavedMethod>> ListMethodsAsync(string customerRef, CancellationToken ct)
    {
        var profiles = await ReadProfilesAsync(RequireProfileId(customerRef, nameof(customerRef)), ct);
        return profiles
            .Select(p => new SavedMethod(p.PaymentProfileId, p.CardType, p.CardLastFour, 0, 0, p.IsDefault))
            .ToList();
    }

    /// <summary>Makes a card the default of its customer.</summary>
    /// <param name="customerRef">The customer profile id.</param>
    /// <param name="methodRef">The payment profile id of the card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is the default.</returns>
    /// <exception cref="ArgumentException">A reference is not a profile id.</exception>
    /// <exception cref="InvalidOperationException">The customer holds no such card.</exception>
    public async Task SetDefaultAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        var customerProfileId = RequireProfileId(customerRef, nameof(customerRef));
        var paymentProfileId = RequireProfileId(methodRef, nameof(methodRef));
        var profile = (await ReadProfilesAsync(customerProfileId, ct))
            .FirstOrDefault(p => p.PaymentProfileId == paymentProfileId)
            ?? throw new InvalidOperationException("Authorize.Net: the customer holds no such card.");
        await _client.MakeDefaultAsync(customerProfileId, profile, ct);
    }

    /// <summary>Removes a card; a card that is gone already is removed.</summary>
    /// <param name="customerRef">The customer profile id.</param>
    /// <param name="methodRef">The payment profile id of the card.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the card is gone.</returns>
    /// <exception cref="ArgumentException">A reference is not a profile id.</exception>
    public async Task RemoveAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        var customerProfileId = RequireProfileId(customerRef, nameof(customerRef));
        var paymentProfileId = RequireProfileId(methodRef, nameof(methodRef));
        try
        {
            await _client.DeletePaymentProfileAsync(customerProfileId, paymentProfileId, ct);
        }
        catch (AuthorizeNetApiException ex) when (ex.Refusal == AuthorizeNetRefusal.NotFound)
        {
            // The card is gone already, which is what was asked for.
        }
    }

    /// <summary>
    /// Charges a stored card. Authorize.Net has no idempotency key, so the charge is stamped with an invoice number
    /// made from the host's key and a charge already made under it is the answer of a retry; a lookup that fails sends
    /// nothing.
    /// </summary>
    /// <param name="instruction">The charge the host asks for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge ended; a refusal is a declined outcome.</returns>
    /// <exception cref="ArgumentException">A reference is not a profile id, the key is blank, or the currency is not
    /// the one the plugin charges in.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="AuthorizeNetApiException">Authorize.Net could not decide the charge.</exception>
    public async Task<StoredChargeResult> ChargeAsync(StoredChargeInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);

        var customerProfileId = RequireProfileId(instruction.CustomerRef, nameof(instruction));
        var paymentProfileId = RequireProfileId(instruction.MethodRef, nameof(instruction));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        if (!string.Equals(instruction.Currency, _currency.Numeric, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "The currency is not the one this plugin charges in.", nameof(instruction));
        }

        var reference = AuthorizeNetReferences.ForCharge(instruction.IdempotencyKey);
        var earlier = await FindByReferenceAsync(reference, ct);
        if (earlier is not null)
        {
            return earlier;
        }

        var charge = await _client.ChargeProfileAsync(
            customerProfileId,
            paymentProfileId,
            _currency,
            instruction.AmountMinor,
            reference,
            instruction.InvoiceReference,
            ct);
        return charge.Kind switch
        {
            AuthorizeNetChargeKind.Approved => Result(
                StoredChargeOutcome.Succeeded, charge.TransactionId, instruction.AmountMinor),
            AuthorizeNetChargeKind.Held => Result(StoredChargeOutcome.Pending, charge.TransactionId, null),
            AuthorizeNetChargeKind.Declined => Result(StoredChargeOutcome.Declined, charge.TransactionId, null),
            _ => throw new InvalidOperationException(
                "Authorize.Net: the charge ended in a way this plugin does not know."),
        };
    }

    /// <summary>Answers whether a key ever charged, and how that charge stands now.</summary>
    /// <param name="customerRef">The customer profile id the charge was made for.</param>
    /// <param name="idempotencyKey">The key the charge was made with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lookup; not found when no transaction carries the key's invoice number.</returns>
    /// <exception cref="ArgumentException">The customer reference is not a profile id, or the key is blank.</exception>
    /// <exception cref="AuthorizeNetApiException">Authorize.Net could not be asked.</exception>
    public async Task<StoredChargeLookup> FindChargeAsync(
        string customerRef, string idempotencyKey, CancellationToken ct)
    {
        RequireProfileId(customerRef, nameof(customerRef));

        var found = await FindByReferenceAsync(AuthorizeNetReferences.ForCharge(idempotencyKey), ct);
        return found is null
            ? new StoredChargeLookup(false, null, null, null, null, null)
            : new StoredChargeLookup(
                true, found.Outcome, found.TransactionId, found.AmountMinor, found.Currency, found.ActionUrl);
    }

    /// <summary>Builds a charge result that needs no action from the payer.</summary>
    /// <param name="outcome">How the charge ended.</param>
    /// <param name="transactionId">The transaction id, or <see langword="null"/> when there is none.</param>
    /// <param name="amountMinor">The amount taken, or <see langword="null"/> when none was taken.</param>
    /// <returns>The result.</returns>
    private StoredChargeResult Result(StoredChargeOutcome outcome, string? transactionId, long? amountMinor)
    {
        var currency = amountMinor is null ? null : _currency.Numeric;
        return new StoredChargeResult(outcome, transactionId, amountMinor, currency, null);
    }

    /// <summary>Looks for the transaction stamped with a charge reference and says how it stands.</summary>
    /// <param name="reference">The invoice number the charge was stamped with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The charge as it stands, or <see langword="null"/> when no transaction carries the reference.</returns>
    /// <exception cref="InvalidOperationException">The transactions found cannot be told apart safely.</exception>
    private async Task<StoredChargeResult?> FindByReferenceAsync(string reference, CancellationToken ct)
    {
        var found = await _client.FindTransactionsAsync(reference, ct);
        if (!found.Any(t => string.Equals(t.InvoiceNumber, reference, StringComparison.Ordinal)))
        {
            return null;
        }

        var match = AuthorizeNetMatches.Choose(found, reference);
        switch (match.Kind)
        {
            case AuthorizeNetStatusKind.Paid when match.TransactionId is { } transactionId:
                var transaction = await _client.GetTransactionAsync(transactionId, ct);
                var amountMinor = transaction.IsFor(transactionId, reference)
                    ? AuthorizeNetCurrencies.ToMinor(transaction.Amount, _currency)
                    : null;

                // A captured answer that does not check out is not reported as taken: it stays pending, which
                // credits nothing.
                return amountMinor is { } taken
                    ? Result(StoredChargeOutcome.Succeeded, transactionId, taken)
                    : Result(StoredChargeOutcome.Pending, transactionId, null);
            case AuthorizeNetStatusKind.Declined:
                return Result(StoredChargeOutcome.Declined, null, null);
            default:
                return Result(StoredChargeOutcome.Pending, null, null);
        }
    }

    /// <summary>Reads the cards of a customer profile; a profile that does not exist holds none.</summary>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The cards.</returns>
    private async Task<IReadOnlyList<AuthorizeNetPaymentProfile>> ReadProfilesAsync(
        string customerProfileId, CancellationToken ct)
    {
        try
        {
            return await _client.GetPaymentProfilesAsync(customerProfileId, ct);
        }
        catch (AuthorizeNetApiException ex) when (ex.Refusal == AuthorizeNetRefusal.NotFound)
        {
            return [];
        }
    }

    /// <summary>Checks that a reference is an id Authorize.Net could have assigned to a profile.</summary>
    /// <param name="reference">The reference the host passes back.</param>
    /// <param name="parameterName">The name of the parameter, for the exception.</param>
    /// <returns>The reference.</returns>
    /// <exception cref="ArgumentException"><paramref name="reference"/> is not a profile id.</exception>
    private static string RequireProfileId(string? reference, string parameterName)
    {
        return reference is not null && AuthorizeNetReferences.IsValidProfileId(reference)
            ? reference
            : throw new ArgumentException("The reference is not a profile id of this plugin.", parameterName);
    }
}
