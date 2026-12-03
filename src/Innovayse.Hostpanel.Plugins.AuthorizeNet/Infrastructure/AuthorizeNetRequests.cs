using System.Net.Mail;
using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to Authorize.Net. Authorize.Net reads a JSON body as the XML of its schema,
/// so
/// the members of every object are written in the order the schema lists them; <see cref="JsonObject"/> keeps the order
/// they
/// are added in.
/// </summary>
internal static class AuthorizeNetRequests
{
    /// <summary>The name of the request that asks for the form token of the payment page; it is the root member of the
    /// body.</summary>
    public const string HostedPageRequest = "getHostedPaymentPageRequest";

    /// <summary>The name of the request that reads one transaction; it is the root member of the body.</summary>
    public const string TransactionDetailsRequest = "getTransactionDetailsRequest";

    /// <summary>The name of the request that lists the unsettled transactions; it is the root member of the
    /// body.</summary>
    public const string UnsettledListRequest = "getUnsettledTransactionListRequest";

    /// <summary>The name of the request that lists the settled batches; it is the root member of the body.</summary>
    public const string SettledBatchListRequest = "getSettledBatchListRequest";

    /// <summary>The name of the request that lists the transactions of a settled batch; it is the root member of the
    /// body.</summary>
    public const string BatchTransactionsRequest = "getTransactionListRequest";

    /// <summary>The name of the request that reads the merchant account; it is the root member of the body.</summary>
    public const string MerchantDetailsRequest = "getMerchantDetailsRequest";

    /// <summary>The name of the request that creates a transaction, here a refund; it is the root member of the
    /// body.</summary>
    public const string CreateTransactionRequest = "createTransactionRequest";

    /// <summary>The name of the request that creates a customer profile; it is the root member of the body.</summary>
    public const string CreateCustomerProfileRequest = "createCustomerProfileRequest";

    /// <summary>The name of the request that reads a customer profile; it is the root member of the body.</summary>
    public const string GetCustomerProfileRequest = "getCustomerProfileRequest";

    /// <summary>The name of the request that changes a payment profile; it is the root member of the body.</summary>
    public const string UpdatePaymentProfileRequest = "updateCustomerPaymentProfileRequest";

    /// <summary>The name of the request that deletes a payment profile; it is the root member of the body.</summary>
    public const string DeletePaymentProfileRequest = "deleteCustomerPaymentProfileRequest";

    /// <summary>The sort key of a transaction list: the moment the transaction was submitted.</summary>
    private const string SortByTime = "submitTimeUTC";

    /// <summary>The longest order description Authorize.Net accepts, in characters.</summary>
    private const int MaxDescriptionLength = 255;

    /// <summary>The transaction type that authorizes and captures in one step.</summary>
    private const string AuthCaptureType = "authCaptureTransaction";

    /// <summary>The transaction type that returns money from a settled transaction.</summary>
    private const string RefundType = "refundTransaction";

    /// <summary>The expiration date Authorize.Net takes for a refund: the card number is masked, so the date is
    /// too.</summary>
    private const string MaskedExpirationDate = "XXXX";

    /// <summary>The transaction type that cancels an unsettled transaction.</summary>
    private const string VoidType = "voidTransaction";

    /// <summary>The start of the masked card number Authorize.Net takes for a stored card it must keep.</summary>
    private const string MaskedCardNumberPrefix = "XXXX";

    /// <summary>The longest e-mail address Authorize.Net accepts for a customer, in characters.</summary>
    private const int MaxEmailLength = 255;

    /// <summary>The processing option that marks a charge the merchant starts on a stored card.</summary>
    private const string SubsequentAuthOption = "true";

    /// <summary>The page size of the transaction lists, the most Authorize.Net returns.</summary>
    public const int PageSize = 1000;

    /// <summary>
    /// Builds the form token request for one payment: one authorize-and-capture transaction under the host's order
    /// number as invoice number, with the payer returned to the host's address from the receipt and from the cancel
    /// button, whose labels follow the host's language. The page takes cards only (a bank account payment could not be
    /// refunded by this plugin) and always asks for the card code. The payer's e-mail address is sent as the customer
    /// e-mail when it is usable, so the receipt can be mailed.
    /// </summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <returns>The JSON body.</returns>
    public static string HostedPage(
        AuthorizeNetCredentials credentials, PaymentInstruction instruction, AuthorizeNetCurrency currency)
    {
        var order = new JsonObject { ["invoiceNumber"] = instruction.OrderNumber };
        if (!string.IsNullOrWhiteSpace(instruction.Description))
        {
            order["description"] = AuthorizeNetText.Cut(instruction.Description.Trim(), MaxDescriptionLength);
        }

        var transaction = new JsonObject
        {
            ["transactionType"] = AuthCaptureType,
            ["amount"] = AuthorizeNetCurrencies.ToValueText(instruction.AmountMinor, currency),
            ["currencyCode"] = currency.Alpha,
        };

        // A card is saved only into the customer profile the host named, so the payer is offered "save this card" and
        // the profile is never created on the payer's behalf. The schema lists the profile before the order.
        var profileId = SavedCardProfile(instruction);
        if (profileId is not null)
        {
            transaction["profile"] = new JsonObject { ["customerProfileId"] = profileId };
        }

        transaction["order"] = order;
        if (AuthorizeNetLineItems.From(instruction.Lines, instruction.AmountMinor, currency) is { } lines)
        {
            transaction["lineItems"] = LineItems(lines);
        }

        var customer = Customer(instruction, profileId is not null);
        if (customer is not null)
        {
            transaction["customer"] = customer;
        }

        var billTo = BillTo(instruction);
        if (billTo is not null)
        {
            transaction["billTo"] = billTo;
        }

        var texts = AuthorizeNetHostedPageTexts.For(instruction.Language);
        var returnOptions = new JsonObject
        {
            ["showReceipt"] = true,
            ["url"] = instruction.ReturnUrl,
            ["urlText"] = texts.Return,
            ["cancelUrl"] = instruction.ReturnUrl,
            ["cancelUrlText"] = texts.Cancel,
        };
        var paymentOptions = new JsonObject
        {
            ["cardCodeRequired"] = true,
            ["showCreditCard"] = true,
            ["showBankAccount"] = false,
        };
        var settings = new JsonArray(
            Setting("hostedPaymentReturnOptions", returnOptions),
            Setting("hostedPaymentPaymentOptions", paymentOptions));
        if (profileId is not null)
        {
            settings.Add(Setting("hostedPaymentCustomerOptions", new JsonObject
            {
                ["showEmail"] = false,
                ["requiredEmail"] = false,
                ["addPaymentProfile"] = true,
            }));
        }

        return Request(
            HostedPageRequest,
            credentials,
            ("transactionRequest", transaction),
            ("hostedPaymentSettings", new JsonObject { ["setting"] = settings }));
    }

    /// <summary>Builds the request that creates a customer profile for a client.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="merchantCustomerId">The merchant customer id, which names the client.</param>
    /// <param name="email">The client's e-mail address, or <see langword="null"/> when none is usable.</param>
    /// <returns>The JSON body.</returns>
    public static string CreateCustomerProfile(
        AuthorizeNetCredentials credentials, string merchantCustomerId, string? email)
    {
        var profile = new JsonObject { ["merchantCustomerId"] = merchantCustomerId };
        if (UsableEmail(email) is { } usable)
        {
            profile["email"] = usable;
        }

        return Request(CreateCustomerProfileRequest, credentials, ("profile", profile));
    }

    /// <summary>Builds the request that reads a customer profile with its payment profiles.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <returns>The JSON body.</returns>
    public static string CustomerProfile(AuthorizeNetCredentials credentials, string customerProfileId)
    {
        return Request(
            GetCustomerProfileRequest,
            credentials,
            ("customerProfileId", JsonValue.Create(customerProfileId)),
            ("includeIssuerInfo", JsonValue.Create(true)));
    }

    /// <summary>
    /// Builds the request that makes a payment profile the customer's default. The card is sent masked, which
    /// Authorize.Net takes as "keep the stored card", so no card data passes through the plugin.
    /// </summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="paymentProfileId">The payment profile to make the default.</param>
    /// <param name="cardLastFour">The last four digits of the stored card.</param>
    /// <returns>The JSON body.</returns>
    public static string MakeDefaultPaymentProfile(
        AuthorizeNetCredentials credentials, string customerProfileId, string paymentProfileId, string cardLastFour)
    {
        var profile = new JsonObject
        {
            ["payment"] = new JsonObject
            {
                ["creditCard"] = new JsonObject
                {
                    ["cardNumber"] = MaskedCardNumberPrefix + cardLastFour,
                    ["expirationDate"] = MaskedExpirationDate,
                },
            },
            ["defaultPaymentProfile"] = true,
            ["customerPaymentProfileId"] = paymentProfileId,
        };
        return Request(
            UpdatePaymentProfileRequest,
            credentials,
            ("customerProfileId", JsonValue.Create(customerProfileId)),
            ("paymentProfile", profile));
    }

    /// <summary>Builds the request that deletes a payment profile.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="paymentProfileId">The payment profile to delete.</param>
    /// <returns>The JSON body.</returns>
    public static string DeletePaymentProfile(
        AuthorizeNetCredentials credentials, string customerProfileId, string paymentProfileId)
    {
        return Request(
            DeletePaymentProfileRequest,
            credentials,
            ("customerProfileId", JsonValue.Create(customerProfileId)),
            ("customerPaymentProfileId", JsonValue.Create(paymentProfileId)));
    }

    /// <summary>
    /// Builds the charge of a stored card: one authorize-and-capture transaction made with the customer's payment
    /// profile, stamped with the reference a retry finds it by, and flagged as a charge the merchant starts
    /// (<c>isSubsequentAuth</c>) because the payer is not present. Authorize.Net keeps the network transaction id of
    /// the first transaction on a profile and sends it to the card network itself, so none is sent here.
    /// </summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="customerProfileId">The customer profile id.</param>
    /// <param name="paymentProfileId">The payment profile to charge.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="amountMinor">The amount to charge, in minor units.</param>
    /// <param name="chargeReference">The invoice number the charge is stamped with.</param>
    /// <param name="description">What the charge is for, or <see langword="null"/> or blank for nothing.</param>
    /// <returns>The JSON body.</returns>
    public static string ChargeProfile(
        AuthorizeNetCredentials credentials,
        string customerProfileId,
        string paymentProfileId,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string chargeReference,
        string? description)
    {
        var order = new JsonObject { ["invoiceNumber"] = chargeReference };
        if (!string.IsNullOrWhiteSpace(description))
        {
            order["description"] = AuthorizeNetText.Cut(description.Trim(), MaxDescriptionLength);
        }

        var transaction = new JsonObject
        {
            ["transactionType"] = AuthCaptureType,
            ["amount"] = AuthorizeNetCurrencies.ToValueText(amountMinor, currency),
            ["currencyCode"] = currency.Alpha,
            ["profile"] = new JsonObject
            {
                ["customerProfileId"] = customerProfileId,
                ["paymentProfile"] = new JsonObject { ["paymentProfileId"] = paymentProfileId },
            },
            ["order"] = order,
            ["processingOptions"] = new JsonObject { ["isSubsequentAuth"] = SubsequentAuthOption },
        };
        return Request(CreateTransactionRequest, credentials, ("transactionRequest", transaction));
    }

    /// <summary>Takes the customer profile id the host named for a payment that is to save the card.</summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <returns>The id, or <see langword="null"/> when the payment does not save a card or the host named no usable
    /// profile.</returns>
    private static string? SavedCardProfile(PaymentInstruction instruction)
    {
        var id = instruction.CustomerRef?.Trim();
        return instruction.SavePaymentMethod && AuthorizeNetReferences.IsValidProfileId(id) ? id : null;
    }

    /// <summary>
    /// Builds the request that cancels an unsettled transaction, so the payer is never charged. A void carries the
    /// transaction it cancels and nothing else.
    /// </summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="transactionId">The transaction id of the unsettled payment.</param>
    /// <returns>The JSON body.</returns>
    public static string Void(AuthorizeNetCredentials credentials, string transactionId)
    {
        var transaction = new JsonObject { ["transactionType"] = VoidType, ["refTransId"] = transactionId };
        return Request(CreateTransactionRequest, credentials, ("transactionRequest", transaction));
    }

    /// <summary>Builds the request that reads the merchant account.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <returns>The JSON body.</returns>
    public static string MerchantDetails(AuthorizeNetCredentials credentials)
    {
        return Request(MerchantDetailsRequest, credentials);
    }

    /// <summary>Builds the <c>lineItems</c> block, one <c>lineItem</c> per invoice line.</summary>
    /// <param name="lines">The line items.</param>
    /// <returns>The block.</returns>
    private static JsonObject LineItems(IReadOnlyList<AuthorizeNetLineItem> lines)
    {
        var items = new JsonArray();
        foreach (var line in lines)
        {
            items.Add(new JsonObject
            {
                ["itemId"] = line.ItemId,
                ["name"] = line.Name,
                ["description"] = line.Description,
                ["quantity"] = line.Quantity,
                ["unitPrice"] = line.UnitPrice,
            });
        }

        return new JsonObject { ["lineItem"] = items };
    }

    /// <summary>Builds the <c>customer</c> block from the customer reference and the e-mail address, or nothing when
    /// the host knows neither in a usable form.</summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <param name="hasProfile">Whether the request names a customer profile, which makes the customer reference a
    /// profile id.</param>
    /// <returns>The block, or <see langword="null"/> when it would be empty.</returns>
    private static JsonObject? Customer(PaymentInstruction instruction, bool hasProfile)
    {
        var customer = new JsonObject();

        // With a customer profile the reference is the profile id, not the merchant's customer id.
        if (!hasProfile && AuthorizeNetPayers.UsableCustomerId(instruction.CustomerRef) is { } id)
        {
            customer["id"] = id;
        }

        if (UsableEmail(instruction.PayerEmail) is { } email)
        {
            customer["email"] = email;
        }

        return customer.Count == 0 ? null : customer;
    }

    /// <summary>Builds the <c>billTo</c> block that prefills the payer's name, phone and country, or nothing when the
    /// host knows none of them in a usable form.</summary>
    /// <param name="instruction">The host's payment instruction.</param>
    /// <returns>The block, or <see langword="null"/> when it would be empty.</returns>
    private static JsonObject? BillTo(PaymentInstruction instruction)
    {
        var billTo = new JsonObject();
        if (AuthorizeNetPayers.SplitName(instruction.PayerName) is { } name)
        {
            if (name.FirstName is not null)
            {
                billTo["firstName"] = name.FirstName;
            }

            billTo["lastName"] = name.LastName;
        }

        if (AuthorizeNetPayers.UsableCountry(instruction.BillingCountry) is { } country)
        {
            billTo["country"] = country;
        }

        if (AuthorizeNetPayers.UsablePhone(instruction.PayerPhone) is { } phone)
        {
            billTo["phoneNumber"] = phone;
        }

        return billTo.Count == 0 ? null : billTo;
    }

    /// <summary>
    /// Takes the payer's e-mail address for the customer block when Authorize.Net can be expected to accept it: a plain
    /// address, no longer than the field. Anything else is left out, so a strange address never fails the payment.
    /// </summary>
    /// <param name="email">The address the host knows, or <see langword="null"/>.</param>
    /// <returns>The trimmed address, or <see langword="null"/> when there is none or it is not usable.</returns>
    private static string? UsableEmail(string? email)
    {
        var trimmed = email?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && trimmed.Length <= MaxEmailLength
            && MailAddress.TryCreate(trimmed, out var parsed)
            && string.Equals(parsed.Address, trimmed, StringComparison.Ordinal)
            ? trimmed
            : null;
    }

    /// <summary>Builds the request that reads one transaction.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="transactionId">The transaction id.</param>
    /// <returns>The JSON body.</returns>
    public static string TransactionDetails(AuthorizeNetCredentials credentials, string transactionId)
    {
        return Request(TransactionDetailsRequest, credentials, ("transId", JsonValue.Create(transactionId)));
    }

    /// <summary>Builds the request for one page of the unsettled transactions.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="page">The page number, from 1.</param>
    /// <returns>The JSON body.</returns>
    public static string UnsettledTransactions(AuthorizeNetCredentials credentials, int page)
    {
        return Request(UnsettledListRequest, credentials, ("sorting", Sorting()), ("paging", Paging(page)));
    }

    /// <summary>Builds the request for the batches settled in a range of dates.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="first">The first settlement date, as UTC text.</param>
    /// <param name="last">The last settlement date, as UTC text.</param>
    /// <returns>The JSON body.</returns>
    public static string SettledBatches(AuthorizeNetCredentials credentials, string first, string last)
    {
        return Request(
            SettledBatchListRequest,
            credentials,
            ("includeStatistics", JsonValue.Create(false)),
            ("firstSettlementDate", JsonValue.Create(first)),
            ("lastSettlementDate", JsonValue.Create(last)));
    }

    /// <summary>Builds the request for one page of the transactions of a settled batch.</summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="batchId">The batch id.</param>
    /// <param name="page">The page number, from 1.</param>
    /// <returns>The JSON body.</returns>
    public static string BatchTransactions(AuthorizeNetCredentials credentials, string batchId, int page)
    {
        return Request(
            BatchTransactionsRequest,
            credentials,
            ("batchId", JsonValue.Create(batchId)),
            ("sorting", Sorting()),
            ("paging", Paging(page)));
    }

    /// <summary>
    /// Builds the refund request: the settled transaction, the last four digits of its card with a masked expiration
    /// date,
    /// and the refund's own invoice number, under which a retry finds it.
    /// </summary>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="transactionId">The transaction id of the settled payment.</param>
    /// <param name="cardLastFour">The last four digits of the card.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="refundReference">The invoice number of the refund.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(
        AuthorizeNetCredentials credentials,
        string transactionId,
        string cardLastFour,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string refundReference)
    {
        var transaction = new JsonObject
        {
            ["transactionType"] = RefundType,
            ["amount"] = AuthorizeNetCurrencies.ToValueText(amountMinor, currency),
            ["currencyCode"] = currency.Alpha,
            ["payment"] = new JsonObject
            {
                ["creditCard"] = new JsonObject
                {
                    ["cardNumber"] = cardLastFour,
                    ["expirationDate"] = MaskedExpirationDate,
                },
            },
            ["refTransId"] = transactionId,
            ["order"] = new JsonObject { ["invoiceNumber"] = refundReference },
        };
        return Request(CreateTransactionRequest, credentials, ("transactionRequest", transaction));
    }

    /// <summary>Wraps the members of a request under its name, after the authentication block every request starts
    /// with.</summary>
    /// <param name="name">The name of the request.</param>
    /// <param name="credentials">The credentials of the environment.</param>
    /// <param name="members">The remaining members, in schema order.</param>
    /// <returns>The JSON body.</returns>
    private static string Request(
        string name, AuthorizeNetCredentials credentials, params (string Name, JsonNode? Value)[] members)
    {
        var body = new JsonObject
        {
            ["merchantAuthentication"] = new JsonObject
            {
                ["name"] = credentials.LoginId,
                ["transactionKey"] = credentials.TransactionKey,
            },
        };
        foreach (var (memberName, value) in members)
        {
            body[memberName] = value;
        }

        return new JsonObject { [name] = body }.ToJsonString();
    }

    /// <summary>Builds one entry of the <c>hostedPaymentSettings</c> list; Authorize.Net takes the value as JSON
    /// written inside a string.</summary>
    /// <param name="name">The setting name.</param>
    /// <param name="value">The setting value.</param>
    /// <returns>The entry.</returns>
    private static JsonObject Setting(string name, JsonObject value)
    {
        return new JsonObject { ["settingName"] = name, ["settingValue"] = value.ToJsonString() };
    }

    /// <summary>Builds the sorting block of a transaction list: newest first.</summary>
    /// <returns>The block.</returns>
    private static JsonObject Sorting()
    {
        return new JsonObject { ["orderBy"] = SortByTime, ["orderDescending"] = true };
    }

    /// <summary>Builds the paging block of a transaction list.</summary>
    /// <param name="page">The page number, from 1.</param>
    /// <returns>The block.</returns>
    private static JsonObject Paging(int page)
    {
        return new JsonObject { ["limit"] = PageSize, ["offset"] = page };
    }
}
