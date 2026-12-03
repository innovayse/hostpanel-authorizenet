namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>Synthetic Authorize.Net answers shaped like the JSON API writes them. Nothing in them is a real id, key or
/// payer.</summary>
internal static class AuthorizeNetSamples
{
    /// <summary>The payment reference every sample uses; it is the invoice number and the gateway order id.</summary>
    public const string Reference = "INV12-1731398400";

    /// <summary>The transaction id of the sample payment.</summary>
    public const string TransactionId = "2149186960";

    /// <summary>The transaction id of the sample refund.</summary>
    public const string RefundTransactionId = "2149186999";

    /// <summary>The form token the sample hosted payment page request answers; it holds characters that need
    /// percent-encoding.</summary>
    public const string Token = "FCfc6VbK+Gzt/f8g4sI0B1bG35q=";

    /// <summary>The free text Authorize.Net puts in a message; no failure of the plugin may repeat it.</summary>
    public const string Detail = "SECRET-DETAIL-TEXT";

    /// <summary>The success block every answer carries.</summary>
    private const string OkMessages =
        "\"messages\":{\"resultCode\":\"Ok\",\"message\":[{\"code\":\"I00001\",\"text\":\"Successful.\"}]}";

    /// <summary>Builds the answer to the hosted payment page request.</summary>
    /// <param name="token">The form token, or <see langword="null"/> to leave it out.</param>
    /// <returns>The JSON.</returns>
    public static string HostedPage(string? token = Token)
    {
        var member = token is null ? string.Empty : "\"token\":\"" + token + "\",";
        return "{" + member + OkMessages + "}";
    }

    /// <summary>Builds a refusal the way Authorize.Net writes it, with a text the plugin must never repeat.</summary>
    /// <param name="code">The message code, for example <c>E00007</c>.</param>
    /// <returns>The JSON.</returns>
    public static string Error(string code)
    {
        return "{\"messages\":{\"resultCode\":\"Error\",\"message\":[{\"code\":\"" + code
            + "\",\"text\":\"" + Detail + "\"}]}}";
    }

    /// <summary>Builds the answer to the transaction details request.</summary>
    /// <param name="status">The transaction status word.</param>
    /// <param name="amount">The amount as the JSON text of the member, so a number or a quoted text; <see
    /// langword="null"/> leaves both amounts out.</param>
    /// <param name="invoiceNumber">The invoice number the transaction was made under.</param>
    /// <param name="id">The transaction id the answer carries.</param>
    /// <param name="card">The masked card number, or <see langword="null"/> for a payment that was not made by
    /// card.</param>
    /// <returns>The JSON.</returns>
    public static string Details(
        string status,
        string? amount = "\"10.50\"",
        string invoiceNumber = Reference,
        string id = TransactionId,
        string? card = "XXXX1111")
    {
        var amounts = amount is null ? string.Empty : ",\"authAmount\":" + amount + ",\"settleAmount\":" + amount;
        var payment = card is null ? string.Empty
            : ",\"payment\":{\"creditCard\":{\"cardNumber\":\"" + card + "\",\"expirationDate\":\"XXXX\"}}";
        return "{\"transaction\":{\"transId\":\"" + id + "\",\"transactionStatus\":\"" + status
            + "\",\"order\":{\"invoiceNumber\":\""
            + invoiceNumber + "\"}" + amounts + payment + "}," + OkMessages + "}";
    }

    /// <summary>Builds one line of a transaction list.</summary>
    /// <param name="status">The transaction status word.</param>
    /// <param name="invoiceNumber">The invoice number, or <see langword="null"/> for a line that has none.</param>
    /// <param name="id">The transaction id.</param>
    /// <returns>The JSON of the line.</returns>
    public static string Line(string status, string? invoiceNumber = Reference, string id = TransactionId)
    {
        var invoice = invoiceNumber is null ? string.Empty : ",\"invoiceNumber\":\"" + invoiceNumber + "\"";
        return "{\"transId\":\"" + id + "\",\"transactionStatus\":\"" + status + "\"" + invoice
            + ",\"settleAmount\":10.5}";
    }

    /// <summary>Builds the answer to a transaction list request.</summary>
    /// <param name="total">The total of the whole list, or <see langword="null"/> to leave the total out.</param>
    /// <param name="lines">The lines of the page, already written as JSON.</param>
    /// <returns>The JSON.</returns>
    public static string TransactionList(long? total, params string[] lines)
    {
        var count = total is null ? string.Empty : "\"totalNumInResultSet\":" + total + ",";
        var transactions = lines.Length == 0 ? string.Empty : "\"transactions\":[" + string.Join(",", lines) + "],";
        return "{" + transactions + count + OkMessages + "}";
    }

    /// <summary>Builds the answer to the settled batch list request.</summary>
    /// <param name="ids">The batch ids.</param>
    /// <returns>The JSON.</returns>
    public static string BatchList(params string[] ids)
    {
        var batches = ids.Length == 0
            ? string.Empty
            : "\"batchList\":[" + string.Join(",",
                ids.Select(id => "{\"batchId\":\"" + id + "\",\"settlementState\":\"settledSuccessfully\"}")) + "],";
        return "{" + batches + OkMessages + "}";
    }

    /// <summary>Builds the answer to an approved refund.</summary>
    /// <param name="id">The transaction id of the refund; <see langword="null"/> leaves it out.</param>
    /// <returns>The JSON.</returns>
    public static string RefundApproved(string? id = RefundTransactionId)
    {
        var member = id is null ? string.Empty : ",\"transId\":\"" + id + "\"";
        return "{\"transactionResponse\":{\"responseCode\":\"1\"" + member + "},\"refId\":\"\"," + OkMessages + "}";
    }

    /// <summary>Builds the answer to an approved void; Authorize.Net answers it with the id of the transaction it
    /// cancelled.</summary>
    /// <param name="id">The transaction id the answer carries.</param>
    /// <returns>The JSON.</returns>
    public static string VoidApproved(string id = TransactionId)
    {
        return "{\"transactionResponse\":{\"responseCode\":\"1\",\"transId\":\"" + id + "\"},\"refId\":\"\","
            + OkMessages + "}";
    }

    /// <summary>Builds the answer to the merchant details request.</summary>
    /// <param name="isTestMode">Whether the account is in test mode, or <see langword="null"/> to leave it out.</param>
    /// <param name="currencies">The currencies the account accepts.</param>
    /// <returns>The JSON.</returns>
    public static string MerchantDetails(bool? isTestMode, params string[] currencies)
    {
        var mode = isTestMode is null ? string.Empty : "\"isTestMode\":" + (isTestMode.Value ? "true" : "false") + ",";
        var list = "\"currencies\":[" + string.Join(",", currencies.Select(c => "\"" + c + "\"")) + "],";
        return "{" + mode + list + "\"merchantName\":\"Example Shop\"," + OkMessages + "}";
    }

    /// <summary>Builds the answer to a refund Authorize.Net did not approve.</summary>
    /// <param name="errorCode">The error code of the transaction, for example <c>54</c>.</param>
    /// <returns>The JSON.</returns>
    public static string RefundRefused(string errorCode)
    {
        return "{\"transactionResponse\":{\"responseCode\":\"3\",\"transId\":\"0\","
            + "\"errors\":[{\"errorCode\":\"" + errorCode
            + "\",\"errorText\":\"" + Detail + "\"}]}," + OkMessages + "}";
    }

    /// <summary>The customer profile id of the sample client.</summary>
    public const string CustomerProfileId = "900100";

    /// <summary>The payment profile id of the sample card.</summary>
    public const string PaymentProfileId = "800200";

    /// <summary>Builds the answer to the customer profile creation request.</summary>
    /// <param name="id">The profile id.</param>
    /// <returns>The JSON.</returns>
    public static string CustomerProfileCreated(string id = CustomerProfileId)
    {
        return "{\"customerProfileId\":\"" + id + "\",\"customerPaymentProfileIdList\":[]," + OkMessages + "}";
    }

    /// <summary>Builds the refusal Authorize.Net answers when the client has a profile already; it names that
    /// profile.</summary>
    /// <param name="id">The id of the existing profile.</param>
    /// <returns>The JSON.</returns>
    public static string CustomerProfileDuplicate(string id = CustomerProfileId)
    {
        return "{\"customerProfileId\":\"" + id + "\",\"messages\":{\"resultCode\":\"Error\","
            + "\"message\":[{\"code\":\"E00039\",\"text\":\"" + Detail + "\"}]}}";
    }

    /// <summary>Builds the answer to the customer profile read request with one masked card.</summary>
    /// <param name="defaultCard">Whether the card is the default one.</param>
    /// <returns>The JSON.</returns>
    public static string CustomerProfile(bool defaultCard = true)
    {
        return "{\"profile\":{\"paymentProfiles\":[{\"customerPaymentProfileId\":\"" + PaymentProfileId
            + "\",\"defaultPaymentProfile\":" + (defaultCard ? "true" : "false")
            + ",\"payment\":{\"creditCard\":{\"cardNumber\":\"XXXX1111\",\"expirationDate\":\"XXXX\","
            + "\"cardType\":\"Visa\"}}}]}," + OkMessages + "}";
    }

    /// <summary>Builds the answer to a request that carries nothing but the success block.</summary>
    /// <returns>The JSON.</returns>
    public static string Done()
    {
        return "{" + OkMessages + "}";
    }

    /// <summary>Builds the answer to a charge of a stored card.</summary>
    /// <param name="responseCode">The response code, for example <c>1</c> for approved.</param>
    /// <param name="id">The transaction id.</param>
    /// <returns>The JSON.</returns>
    public static string Charge(string responseCode, string id = TransactionId)
    {
        return "{\"transactionResponse\":{\"responseCode\":\"" + responseCode + "\",\"transId\":\"" + id
            + "\"},\"refId\":\"\"," + OkMessages + "}";
    }
}
