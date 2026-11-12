using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>Reading a payment's state: paid only on a captured transaction that checks out, and nothing guessed about a
/// payment nobody has paid.</summary>
public sealed class AuthorizeNetGetStatusTests
{
    /// <summary>The key the plugin keeps the captured transaction of the sample payment under.</summary>
    private const string LedgerKey = "authorizenet:transaction:" + AuthorizeNetSamples.Reference;

    /// <summary>Sets up the lists so that the unsettled one holds the given lines and no batch has settled.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="lines">The lines of the unsettled list.</param>
    private static void Unsettled(GatewayHarness harness, params string[] lines)
    {
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(lines.Length, lines));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
    }

    /// <summary>Asks the gateway about the sample payment, with a captured transaction listed and the given details
    /// answered.</summary>
    /// <param name="details">The answer to the details request.</param>
    /// <returns>The harness and the status.</returns>
    private static async Task<(GatewayHarness Harness, GatewayPaymentStatus Status)> AskWithDetailsAsync(string details)
    {
        var harness = new GatewayHarness();
        Unsettled(harness, AuthorizeNetSamples.Line("capturedPendingSettlement"));
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, details);

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        return (harness, status);
    }

    /// <summary>Asserts the captured transaction did not check out: the payment stays pending, a warning is written and
    /// nothing is kept.</summary>
    /// <param name="details">The answer to the details request.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    private static async Task AssertNotCreditedAsync(string details)
    {
        var (harness, status) = await AskWithDetailsAsync(details);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Null(status.AmountMinor);
        Assert.Contains(
            harness.Logger.Entries,
            e => e.Level == LogLevel.Warning && e.Message.Contains(AuthorizeNetSamples.Reference,
                StringComparison.Ordinal));
        Assert.Equal(0, harness.Store.Writes);
    }

    /// <summary>A payment nobody has paid has no transaction: it is pending, never declined.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPendingWhenNoTransactionExists()
    {
        var harness = new GatewayHarness();
        Unsettled(harness);

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Null(status.TransactionId);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.TransactionDetailsRequest));
    }

    /// <summary>A captured transaction is paid, with its id, the exact amount in minor units and the numeric currency,
    /// and the plugin keeps it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPaidForACapturedTransaction()
    {
        var (harness, status) = await AskWithDetailsAsync(AuthorizeNetSamples.Details("capturedPendingSettlement"));

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(AuthorizeNetSamples.TransactionId, status.TransactionId);
        Assert.Equal(1050, status.AmountMinor);
        Assert.Equal("840", status.Currency);
        Assert.Equal("capturedPendingSettlement", status.RawStatus);
        Assert.Equal(AuthorizeNetSamples.TransactionId, harness.Store.Values[LedgerKey]);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.TransactionDetailsRequest).Content();
        Assert.Equal(AuthorizeNetSamples.TransactionId, content.RootElement.GetProperty("transId").GetString());
    }

    /// <summary>An amount Authorize.Net writes as a number is read exactly.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReadsAnAmountWrittenAsANumber()
    {
        var (_, status) = await AskWithDetailsAsync(
            AuthorizeNetSamples.Details("settledSuccessfully", amount: "10.50"));

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(1050, status.AmountMinor);
    }

    /// <summary>Once a payment is known to be paid its transaction is read from the store, and the lists are not read
    /// again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UsesTheKeptTransactionTheSecondTime()
    {
        var (harness, _) = await AskWithDetailsAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        var listCalls = harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest);

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(listCalls, harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest));
        Assert.Equal(2, harness.Handler.Count(AuthorizeNetRequests.TransactionDetailsRequest));
        Assert.Equal(1, harness.Store.Writes);
    }

    /// <summary>A kept text that is not a transaction id is ignored and the lists are read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IgnoresAKeptTextThatIsNotATransactionId()
    {
        var harness = new GatewayHarness();
        await harness.Store.SetAsync(LedgerKey, "not-an-id", CancellationToken.None);
        Unsettled(harness);

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal(1, harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest));
    }

    /// <summary>A payment that settled is found in the batch lists when the unsettled list no longer holds
    /// it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_FindsASettledPaymentInItsBatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList("777"));
        harness.Handler.Reply(
            AuthorizeNetRequests.BatchTransactionsRequest,
            AuthorizeNetSamples.TransactionList(2, AuthorizeNetSamples.Line("settledSuccessfully", "OTHER-1", "5"),
                AuthorizeNetSamples.Line("settledSuccessfully")));
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully"));

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.BatchTransactionsRequest).Content();
        Assert.Equal("777", content.RootElement.GetProperty("batchId").GetString());
    }

    /// <summary>When every attempt was refused the payment is declined, and nothing is read in detail or
    /// kept.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IsDeclinedWhenEveryAttemptWasRefused()
    {
        var harness = new GatewayHarness();
        Unsettled(harness, AuthorizeNetSamples.Line("declined"));

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal("declined", status.RawStatus);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.TransactionDetailsRequest));
        Assert.Equal(0, harness.Store.Writes);
    }

    /// <summary>A payment held for review is pending.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IsPendingWhileThePaymentIsHeldForReview()
    {
        var harness = new GatewayHarness();
        Unsettled(harness, AuthorizeNetSamples.Line("FDSPendingReview"));

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Equal("FDSPendingReview", status.RawStatus);
    }

    /// <summary>A transaction of another invoice number is not this payment, however captured it is.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_IgnoresTheTransactionOfAnotherPayment()
    {
        var harness = new GatewayHarness();
        Unsettled(harness, AuthorizeNetSamples.Line("settledSuccessfully", "OTHER-1"));

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>Two captured transactions under one reference cannot be told apart, so the question is raised and not
    /// answered.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesTwoCapturedTransactions()
    {
        var harness = new GatewayHarness();
        Unsettled(
            harness,
            AuthorizeNetSamples.Line("capturedPendingSettlement"),
            AuthorizeNetSamples.Line("capturedPendingSettlement", id: "2149186961"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None));
    }

    /// <summary>The answer for another invoice number is not credited.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_DoesNotCreditAnAnswerForAnotherInvoiceNumber()
    {
        await AssertNotCreditedAsync(AuthorizeNetSamples.Details("settledSuccessfully", invoiceNumber: "OTHER-1"));
    }

    /// <summary>The answer for another transaction is not credited.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_DoesNotCreditAnAnswerForAnotherTransaction()
    {
        await AssertNotCreditedAsync(AuthorizeNetSamples.Details("settledSuccessfully", id: "999"));
    }

    /// <summary>An amount that is missing, zero, has too many decimals or is not a number is not credited, and is never
    /// rounded.</summary>
    /// <param name="amount">The JSON text of the amount member; <see langword="null"/> leaves the amount out.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("\"0.00\"")]
    [InlineData("\"-10.50\"")]
    [InlineData("\"10.505\"")]
    [InlineData("\"abc\"")]
    [InlineData("\"99999999999999999999999999\"")]
    public async Task GetStatusAsync_DoesNotCreditAnAmountThatIsNotExactlyKnown(string? amount)
    {
        await AssertNotCreditedAsync(AuthorizeNetSamples.Details("settledSuccessfully", amount));
    }

    /// <summary>The kept transaction is read again and a status that is no longer a capture is passed on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ReportsWhatTheKeptTransactionIsNow()
    {
        var harness = new GatewayHarness();
        await harness.Store.SetAsync(LedgerKey, AuthorizeNetSamples.TransactionId, CancellationToken.None);
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetSamples.Details("voided"));

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest));
    }

    /// <summary>A refusal while the lists are read is raised, never read as a state, so the host asks again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RaisesARefusalOfTheList()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.Error("E00007"));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None));

        Assert.Equal("E00007", ex.Code);
    }

    /// <summary>A gateway order id this plugin could not have issued is refused before any call.</summary>
    /// <param name="gatewayOrderId">The gateway order id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("123456789012345678901")]
    public async Task GetStatusAsync_RefusesAnIdThatIsNotAReference(string gatewayOrderId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.GetStatusAsync(gatewayOrderId, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
