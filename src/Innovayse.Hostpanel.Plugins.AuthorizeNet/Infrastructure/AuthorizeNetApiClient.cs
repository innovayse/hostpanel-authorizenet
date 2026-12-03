using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Authorize.Net JSON API calls this plugin uses: the form token of the hosted payment
/// page, the transaction lists and details, and refunds. Every call goes through the shared <see cref="PluginHttp"/>.
/// It turns every failure into an <see cref="AuthorizeNetApiException"/> and never logs or reports a credential, a
/// form token or a response body.
/// </summary>
internal sealed class AuthorizeNetApiClient : IAuthorizeNetApi
{
    /// <summary>The operation name of the form token call, for messages.</summary>
    private const string CreatePaymentOperation = "create payment";

    /// <summary>The operation name of the transaction details call, for messages.</summary>
    private const string GetTransactionOperation = "get transaction";

    /// <summary>The operation name of the unsettled transaction list call, for messages.</summary>
    private const string ListUnsettledOperation = "list unsettled transactions";

    /// <summary>The operation name of the settled batch list call, for messages.</summary>
    private const string ListBatchesOperation = "list settled batches";

    /// <summary>The operation name of the batch transaction list call, for messages.</summary>
    private const string ListBatchOperation = "list batch transactions";

    /// <summary>The operation name of the refund call, for messages.</summary>
    private const string RefundOperation = "refund";

    /// <summary>The operation name of the void call, for messages.</summary>
    private const string VoidOperation = "void";

    /// <summary>The operation name of the merchant details call, for messages.</summary>
    private const string MerchantDetailsOperation = "get merchant details";

    /// <summary>The operation name of the customer profile creation call, for messages.</summary>
    private const string EnsureCustomerOperation = "ensure customer profile";

    /// <summary>The operation name of the customer profile read call, for messages.</summary>
    private const string GetProfileOperation = "get customer profile";

    /// <summary>The operation name of the default payment profile call, for messages.</summary>
    private const string MakeDefaultOperation = "make payment profile default";

    /// <summary>The operation name of the payment profile deletion call, for messages.</summary>
    private const string DeleteProfileOperation = "delete payment profile";

    /// <summary>The operation name of the stored card charge call, for messages.</summary>
    private const string ChargeOperation = "charge stored card";

    /// <summary>The message code Authorize.Net answers when the customer profile exists already; the answer names the
    /// existing profile.</summary>
    private const string DuplicateCustomerCode = "E00039";

    /// <summary>The response code of an approved transaction.</summary>
    private const string ApprovedResponseCode = "1";

    /// <summary>The response code of a declined transaction.</summary>
    private const string DeclinedResponseCode = "2";

    /// <summary>The response code of a transaction held for review.</summary>
    private const string HeldResponseCode = "4";

    /// <summary>
    /// How many days back the settled batches are read. Authorize.Net refuses a range of more than 31 days, and the
    /// day of the call itself is inside the range, so thirty days leave no doubt about the limit.
    /// </summary>
    private const int SettledLookbackDays = 30;

    /// <summary>
    /// The most pages of one list the client reads before it gives up; with 1000 lines a page that is far more than an
    /// account holds.
    /// </summary>
    private const int MaxPages = 10;

    /// <summary>The most settled batches the client reads in one search.</summary>
    private const int MaxBatches = 100;

    /// <summary>The most bytes of one answer the client reads; a page of 1000 lines stays well inside it.</summary>
    private const int MaxBodyBytes = 8 * 1024 * 1024;

    /// <summary>The format Authorize.Net takes for a settlement date: UTC, to the second.</summary>
    private const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss'Z'";

    /// <summary>The longest one call, and then the read of its answer, may take.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How the JSON answers of Authorize.Net are read: property names are given on the wire records.</summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>HTTP client used for every call to Authorize.Net.</summary>
    private readonly HttpClient _http;

    /// <summary>The shared helper every call is sent and read through.</summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>The API address of the environment every call goes to.</summary>
    private readonly Uri _api;

    /// <summary>The credentials every call is authorised with; never written to a log or a message.</summary>
    private readonly AuthorizeNetCredentials _credentials;

    /// <summary>The clock the settled batch range is computed from.</summary>
    private readonly TimeProvider _time;

    /// <summary>Structured logger; credentials, tokens and bodies are never logged.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes the client.</summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="mode">The environment the calls go to.</param>
    /// <param name="credentials">The credentials of that environment.</param>
    /// <param name="time">The clock the settled batch range and the deadlines are computed from.</param>
    /// <param name="logger">Structured logger.</param>
    public AuthorizeNetApiClient(
        HttpClient http,
        AuthorizeNetMode mode,
        AuthorizeNetCredentials credentials,
        TimeProvider time,
        ILogger logger)
    {
        _http = http;
        _pluginHttp = new PluginHttp(time);
        _api = AuthorizeNetEndpoints.ApiFor(mode);
        _credentials = credentials;
        _time = time;
        _logger = logger;
    }

    /// <summary>
    /// Gets the bytes that start a UTF-8 text with a byte order mark, which Authorize.Net puts before its JSON.
    /// </summary>
    private static ReadOnlySpan<byte> ByteOrderMark => [0xEF, 0xBB, 0xBF];

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the call, answered without a token, or could not be reached.
    /// </exception>
    public async Task<string> CreateHostedPageTokenAsync(
        PaymentInstruction instruction, AuthorizeNetCurrency currency, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.HostedPage(_credentials, instruction, currency);
        var answer = await SendAsync<AuthorizeNetHostedPageWire>(CreatePaymentOperation, body, ct);
        EnsureOk(CreatePaymentOperation, answer.Messages);
        return string.IsNullOrWhiteSpace(answer.Token)
            ? throw Unusable(CreatePaymentOperation)
            : answer.Token;
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused a call, answered with something unreadable, holds more than the client reads, or could
    /// not be reached.
    /// </exception>
    public async Task<IReadOnlyList<AuthorizeNetTransactionSummary>> FindTransactionsAsync(
        string invoiceNumber, CancellationToken ct)
    {
        var found = await ListUnsettledAsync(invoiceNumber, ct);
        found.AddRange(await ListSettledAsync(invoiceNumber, ct));
        return found;
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the call, answered without a transaction, or could not be reached.
    /// </exception>
    public async Task<AuthorizeNetTransaction> GetTransactionAsync(string transactionId, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.TransactionDetails(_credentials, transactionId);
        var answer = await SendAsync<AuthorizeNetTransactionDetailsWire>(GetTransactionOperation, body, ct);
        EnsureOk(GetTransactionOperation, answer.Messages);
        return answer.Transaction?.ToDomain() ?? throw Unusable(GetTransactionOperation);
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the refund, did not approve it, or could not be reached.
    /// </exception>
    public async Task<string> RefundAsync(
        string transactionId,
        string cardLastFour,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string refundReference,
        CancellationToken ct)
    {
        var body = AuthorizeNetRequests.Refund(
            _credentials, transactionId, cardLastFour, currency, amountMinor, refundReference);
        var answer = await SendAsync<AuthorizeNetCreateTransactionWire>(RefundOperation, body, ct);
        EnsureOk(RefundOperation, answer.Messages);

        var outcome = answer.TransactionResponse ?? throw Unusable(RefundOperation);
        if (!string.Equals(outcome.ResponseCode, ApprovedResponseCode, StringComparison.Ordinal))
        {
            throw Refused(RefundOperation, outcome.Errors?.FirstOrDefault()?.ErrorCode);
        }

        // An approved refund without a usable id is raised: the retry finds it again by its invoice number.
        if (outcome.TransId is { } refundId && AuthorizeNetReferences.IsValidTransactionId(refundId))
        {
            return refundId;
        }

        throw Unusable(RefundOperation);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Authorize.Net answers a void with the id of the transaction it cancelled, so the id that was asked about is the
    /// reference of the void, and a retry of a void that went through can be answered without sending it again.
    /// </remarks>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the void, did not approve it, or could not be reached.
    /// </exception>
    public async Task<string> VoidAsync(string transactionId, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.Void(_credentials, transactionId);
        var answer = await SendAsync<AuthorizeNetCreateTransactionWire>(VoidOperation, body, ct);
        EnsureOk(VoidOperation, answer.Messages);

        var outcome = answer.TransactionResponse ?? throw Unusable(VoidOperation);
        return string.Equals(outcome.ResponseCode, ApprovedResponseCode, StringComparison.Ordinal)
            ? transactionId
            : throw Refused(VoidOperation, outcome.Errors?.FirstOrDefault()?.ErrorCode);
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the call, answered without saying whether the account is in test mode, or could not be
    /// reached.
    /// </exception>
    public async Task<AuthorizeNetMerchantDetails> GetMerchantDetailsAsync(CancellationToken ct)
    {
        var body = AuthorizeNetRequests.MerchantDetails(_credentials);
        var answer = await SendAsync<AuthorizeNetMerchantDetailsWire>(MerchantDetailsOperation, body, ct);
        EnsureOk(MerchantDetailsOperation, answer.Messages);
        return answer.ToDomain() ?? throw Unusable(MerchantDetailsOperation);
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the call, answered without a profile id, or could not be reached.
    /// </exception>
    public async Task<string> EnsureCustomerProfileAsync(
        string merchantCustomerId, string? email, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.CreateCustomerProfile(_credentials, merchantCustomerId, email);
        var answer = await SendAsync<AuthorizeNetCustomerProfileIdWire>(EnsureCustomerOperation, body, ct);

        // A client that has a profile already is refused with this code and the answer names that profile.
        var exists = string.Equals(answer.Messages?.FirstCode, DuplicateCustomerCode, StringComparison.Ordinal);
        if (!exists)
        {
            EnsureOk(EnsureCustomerOperation, answer.Messages);
        }

        return answer.CustomerProfileId is { } profileId && AuthorizeNetReferences.IsValidProfileId(profileId)
            ? profileId
            : throw Unusable(EnsureCustomerOperation);
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net refused the call, answered without the profile, or could not be reached.
    /// </exception>
    public async Task<IReadOnlyList<AuthorizeNetPaymentProfile>> GetPaymentProfilesAsync(
        string customerProfileId, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.CustomerProfile(_credentials, customerProfileId);
        var answer = await SendAsync<AuthorizeNetCustomerProfileWire>(GetProfileOperation, body, ct);
        EnsureOk(GetProfileOperation, answer.Messages);

        var profile = answer.Profile ?? throw Unusable(GetProfileOperation);
        return (profile.PaymentProfiles ?? [])
            .Select(wire => wire.ToDomain())
            .OfType<AuthorizeNetPaymentProfile>()
            .Where(p => p.CardLastFour is not null)
            .ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">Authorize.Net refused the call or could not be reached.</exception>
    public async Task MakeDefaultAsync(
        string customerProfileId, AuthorizeNetPaymentProfile profile, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.MakeDefaultPaymentProfile(
            _credentials,
            customerProfileId,
            profile.PaymentProfileId,
            profile.CardLastFour ?? throw Unusable(MakeDefaultOperation));
        var answer = await SendAsync<AuthorizeNetMessagesOnlyWire>(MakeDefaultOperation, body, ct);
        EnsureOk(MakeDefaultOperation, answer.Messages);
    }

    /// <inheritdoc/>
    /// <exception cref="AuthorizeNetApiException">Authorize.Net refused the call or could not be reached.</exception>
    public async Task DeletePaymentProfileAsync(
        string customerProfileId, string paymentProfileId, CancellationToken ct)
    {
        var body = AuthorizeNetRequests.DeletePaymentProfile(_credentials, customerProfileId, paymentProfileId);
        var answer = await SendAsync<AuthorizeNetMessagesOnlyWire>(DeleteProfileOperation, body, ct);
        EnsureOk(DeleteProfileOperation, answer.Messages);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// An approved charge, a declined one and one held for review are answers. Any other refusal is raised, because
    /// the charge may not have been decided and the caller must not treat it as final.
    /// </remarks>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net could not decide the charge, answered with something unreadable, or could not be reached.
    /// </exception>
    public async Task<AuthorizeNetCharge> ChargeProfileAsync(
        string customerProfileId,
        string paymentProfileId,
        AuthorizeNetCurrency currency,
        long amountMinor,
        string chargeReference,
        string? description,
        CancellationToken ct)
    {
        var body = AuthorizeNetRequests.ChargeProfile(
            _credentials, customerProfileId, paymentProfileId, currency, amountMinor, chargeReference, description);
        var answer = await SendAsync<AuthorizeNetCreateTransactionWire>(ChargeOperation, body, ct);
        var outcome = answer.TransactionResponse;
        if (outcome is null)
        {
            EnsureOk(ChargeOperation, answer.Messages);
            throw Unusable(ChargeOperation);
        }

        var transactionId = AuthorizeNetReferences.IsValidTransactionId(outcome.TransId) ? outcome.TransId : null;
        switch (outcome.ResponseCode)
        {
            case ApprovedResponseCode:
                // An approved charge without a usable id is raised: the retry finds it by its invoice number.
                return transactionId is null
                    ? throw Unusable(ChargeOperation)
                    : new AuthorizeNetCharge(AuthorizeNetChargeKind.Approved, transactionId);
            case DeclinedResponseCode:
                return new AuthorizeNetCharge(AuthorizeNetChargeKind.Declined, transactionId);
            case HeldResponseCode:
                return new AuthorizeNetCharge(AuthorizeNetChargeKind.Held, transactionId);
            default:
                var error = outcome.Errors?.FirstOrDefault()?.ErrorCode;
                if (AuthorizeNetResponseCodes.TryClassify(error, out var refusal)
                    && refusal == AuthorizeNetRefusal.Rejected)
                {
                    return new AuthorizeNetCharge(AuthorizeNetChargeKind.Declined, transactionId);
                }

                throw Refused(ChargeOperation, error);
        }
    }

    /// <summary>Reads the unsettled transactions and keeps those made under an invoice number.</summary>
    /// <param name="invoiceNumber">The invoice number to look for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching transactions.</returns>
    private async Task<List<AuthorizeNetTransactionSummary>> ListUnsettledAsync(
        string invoiceNumber, CancellationToken ct)
    {
        return await ReadPagesAsync(
            ListUnsettledOperation,
            page => AuthorizeNetRequests.UnsettledTransactions(_credentials, page),
            invoiceNumber,
            ct);
    }

    /// <summary>
    /// Reads the transactions of the batches settled in the last thirty days and keeps those made under an invoice
    /// number.
    /// </summary>
    /// <param name="invoiceNumber">The invoice number to look for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The matching transactions.</returns>
    private async Task<List<AuthorizeNetTransactionSummary>> ListSettledAsync(
        string invoiceNumber, CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        var batchesBody = AuthorizeNetRequests.SettledBatches(
            _credentials,
            now.AddDays(-SettledLookbackDays).UtcDateTime.ToString(DateFormat, CultureInfo.InvariantCulture),
            now.UtcDateTime.ToString(DateFormat, CultureInfo.InvariantCulture));
        var batches = await SendAsync<AuthorizeNetBatchListWire>(ListBatchesOperation, batchesBody, ct);
        EnsureOk(ListBatchesOperation, batches.Messages);

        var ids = batches.BatchList ?? [];
        if (ids.Count > MaxBatches)
        {
            throw new AuthorizeNetApiException(
                ListBatchesOperation, AuthorizeNetFailureKind.ListTooLong, HttpStatusCode.OK);
        }

        var found = new List<AuthorizeNetTransactionSummary>();
        foreach (var batch in ids)
        {
            var batchId = batch.BatchId;
            if (string.IsNullOrWhiteSpace(batchId))
            {
                throw Unusable(ListBatchesOperation);
            }

            found.AddRange(await ReadPagesAsync(
                ListBatchOperation,
                page => AuthorizeNetRequests.BatchTransactions(_credentials, batchId, page),
                invoiceNumber,
                ct));
        }

        return found;
    }

    /// <summary>
    /// Reads a transaction list page by page until the whole list is read. A list that is longer than the client
    /// reads, or whose size cannot be told, is raised: a search that saw only part of the list could miss the payment
    /// and take a paid one for unpaid.
    /// </summary>
    /// <param name="operation">What is being done, for messages.</param>
    /// <param name="requestForPage">Builds the request body of a page, from its number counted from 1.</param>
    /// <param name="invoiceNumber">The invoice number to keep.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transactions of the list made under the invoice number.</returns>
    /// <exception cref="AuthorizeNetApiException">The list cannot be read completely.</exception>
    private async Task<List<AuthorizeNetTransactionSummary>> ReadPagesAsync(
        string operation, Func<int, string> requestForPage, string invoiceNumber, CancellationToken ct)
    {
        var found = new List<AuthorizeNetTransactionSummary>();
        long seen = 0;
        for (var page = 1; page <= MaxPages; page++)
        {
            var answer = await SendAsync<AuthorizeNetTransactionListWire>(operation, requestForPage(page), ct);
            EnsureOk(operation, answer.Messages);

            var lines = answer.Transactions ?? [];
            seen += lines.Count;
            found.AddRange(lines
                .Where(line => string.Equals(line.InvoiceNumber, invoiceNumber, StringComparison.Ordinal))
                .Select(line => line.ToDomain()));

            // A short page with no total is the whole list; a full page with no total cannot be told from a cut one.
            var total = answer.TotalNumInResultSet
                ?? (lines.Count < AuthorizeNetRequests.PageSize ? seen : throw Unusable(operation));
            if (seen >= total)
            {
                return found;
            }

            if (lines.Count == 0)
            {
                throw Unusable(operation);
            }
        }

        throw new AuthorizeNetApiException(operation, AuthorizeNetFailureKind.ListTooLong, HttpStatusCode.OK);
    }

    /// <summary>Sends a call and reads the answer, through the shared <see cref="PluginHttp"/>.</summary>
    /// <typeparam name="T">The wire record of the answer.</typeparam>
    /// <param name="operation">What is being done, for messages.</param>
    /// <param name="jsonBody">The JSON body, which holds the credentials and is never logged.</param>
    /// <param name="ct">Cancellation token of the caller; a cancellation it asked for stays a cancellation.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="AuthorizeNetApiException">
    /// Authorize.Net answered with a failure status or something unreadable, or could not be reached in time.
    /// </exception>
    private async Task<T> SendAsync<T>(string operation, string jsonBody, CancellationToken ct)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, _api)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, _api);

            // Authorize.Net answers every call with 200, even a refusal; any other status is a failure of the
            // connection.
            if (response.StatusCode != HttpStatusCode.OK)
            {
                _logger.LogWarning(
                    "Authorize.Net {Operation} answered HTTP {Status}", operation, (int)response.StatusCode);
                throw new AuthorizeNetApiException(operation, AuthorizeNetFailureKind.HttpStatus, response.StatusCode);
            }

            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxBodyBytes, RequestTimeout, ct);
            return Read<T>(bytes, operation);
        }
        catch (PluginHttpException ex)
        {
            _logger.LogWarning("Authorize.Net {Operation} did not complete: {Fault}", operation, ex.Fault);
            throw new AuthorizeNetApiException(operation, KindOf(ex.Fault));
        }
    }

    /// <summary>Says which kind of failure a fault of the shared HTTP helper is, through an explicit table.</summary>
    /// <param name="fault">The fault the helper reported.</param>
    /// <returns>The failure kind of this plugin.</returns>
    private static AuthorizeNetFailureKind KindOf(PluginHttpFault fault)
    {
        return fault switch
        {
            PluginHttpFault.TimedOut => AuthorizeNetFailureKind.TimedOut,
            PluginHttpFault.TooLarge => AuthorizeNetFailureKind.UnusableAnswer,
            _ => AuthorizeNetFailureKind.Unreachable,
        };
    }

    /// <summary>Builds the failure of an answer that is not readable or not complete.</summary>
    /// <param name="operation">What is being done, for messages.</param>
    /// <returns>The exception to throw.</returns>
    private static AuthorizeNetApiException Unusable(string operation)
    {
        return new AuthorizeNetApiException(operation, AuthorizeNetFailureKind.UnusableAnswer, HttpStatusCode.OK);
    }


    /// <summary>
    /// Builds the failure of a refusal from the table of documented codes. A code that is missing or not in the table
    /// is not a refusal this plugin understands, so it is an unusable answer and its text is never repeated.
    /// </summary>
    /// <param name="operation">What is being done, for messages.</param>
    /// <param name="code">The code as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns>The exception to throw.</returns>
    private AuthorizeNetApiException Refused(string operation, string? code)
    {
        if (!AuthorizeNetResponseCodes.TryClassify(code, out var refusal))
        {
            _logger.LogWarning("Authorize.Net {Operation} was refused with a code that is not documented", operation);
            return Unusable(operation);
        }

        _logger.LogWarning("Authorize.Net {Operation} was refused: {Refusal}", operation, refusal);
        return new AuthorizeNetApiException(
            operation, AuthorizeNetFailureKind.Refused, HttpStatusCode.OK, code, refusal);
    }

    /// <summary>Reads an answer body into a wire record, without the byte order mark that precedes it.</summary>
    /// <typeparam name="T">The wire record.</typeparam>
    /// <param name="bytes">The response body.</param>
    /// <param name="operation">What is being done, for messages.</param>
    /// <returns>The record.</returns>
    /// <exception cref="AuthorizeNetApiException">The body is not the JSON the call promises.</exception>
    private static T Read<T>(byte[] bytes, string operation)
        where T : class
    {
        ReadOnlySpan<byte> json = bytes;
        if (json.StartsWith(ByteOrderMark))
        {
            json = json[ByteOrderMark.Length..];
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions) ?? throw Unusable(operation);
        }
        catch (JsonException)
        {
            // The parse error is not kept as the inner exception: its message quotes the start of the body.
            throw Unusable(operation);
        }
    }

    /// <summary>Raises the failure an answer reports in its messages.</summary>
    /// <param name="operation">What is being done, for messages.</param>
    /// <param name="messages">The messages block of the answer; may be <see langword="null"/> when it has none.</param>
    /// <exception cref="AuthorizeNetApiException">The answer has no messages, or its result is not Ok.</exception>
    private void EnsureOk(string operation, AuthorizeNetMessagesWire? messages)
    {
        if (messages is null)
        {
            throw Unusable(operation);
        }

        if (!messages.IsOk)
        {
            throw Refused(operation, messages.FirstCode);
        }
    }
}
