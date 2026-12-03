using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>A payment the host was told was paid and that Authorize.Net takes back later is reported as reversed;
/// every other payment keeps its earlier answer.</summary>
public sealed class AuthorizeNetReversalTests
{
    /// <summary>The key the plugin keeps the captured transaction of the sample payment under.</summary>
    private const string LedgerKey = "authorizenet:transaction:" + AuthorizeNetSamples.Reference;

    /// <summary>The key that marks the sample payment as voided by the host's own refund.</summary>
    private const string VoidedKey = "authorizenet:voided:" + AuthorizeNetSamples.Reference;

    /// <summary>Builds a harness whose store holds the sample payment and whose details carry a status.</summary>
    /// <param name="status">The status word of the details.</param>
    /// <param name="seenPaid">Whether the plugin has reported the payment paid before.</param>
    /// <returns>The harness.</returns>
    private static async Task<GatewayHarness> HarnessAsync(string status, bool seenPaid)
    {
        var harness = new GatewayHarness();
        if (seenPaid)
        {
            await harness.Store.SetAsync(LedgerKey, AuthorizeNetSamples.TransactionId, CancellationToken.None);
        }

        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetSamples.Details(status));
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(
            1, AuthorizeNetSamples.Line(status)));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        return harness;
    }

    /// <summary>A payment reported paid and then voided, returned or failed at settlement is reversed.</summary>
    /// <param name="status">The status word Authorize.Net now reports.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("voided")]
    [InlineData("returnedItem")]
    [InlineData("settlementError")]
    public async Task GetStatusAsync_PaymentTakenBackAfterBeingPaid_IsReversed(string status)
    {
        var harness = await HarnessAsync(status, seenPaid: true);

        var result = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Reversed, result.State);
        Assert.Null(result.TransactionId);
        Assert.Equal(status, result.RawStatus);
    }

    /// <summary>The void the host asked for as a full refund is not a reversal; it stays declined as before.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_VoidMadeByTheHostsOwnRefund_IsNotReversed()
    {
        var harness = await HarnessAsync("voided", seenPaid: true);
        await harness.Store.SetAsync(VoidedKey, "1", CancellationToken.None);

        var result = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
    }

    /// <summary>A payment never reported paid that is voided was never taken: declined, not reversed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_VoidedPaymentNeverSeenPaid_IsDeclined()
    {
        var harness = await HarnessAsync("voided", seenPaid: false);

        var result = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
    }

    /// <summary>The host's full refund of an unsettled payment marks the void before it is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_VoidOfAnUnsettledPayment_MarksTheVoid()
    {
        var harness = await HarnessAsync("capturedPendingSettlement", seenPaid: true);
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.VoidApproved());

        await harness.Gateway.RefundAsync(
            new RefundInstruction(AuthorizeNetSamples.Reference, 1050, "refund-1", 0),
            CancellationToken.None);

        Assert.True(harness.Store.Values.ContainsKey(VoidedKey));
    }

    /// <summary>A paid payment that saved a card to the profile reports the card in its paid status.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaidPaymentThatSavedACard_ReportsTheSavedMethod()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1, AuthorizeNetSamples.Line("capturedPendingSettlement")));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(
            AuthorizeNetRequests.TransactionDetailsRequest,
            "{\"transaction\":{\"transId\":\"" + AuthorizeNetSamples.TransactionId
            + "\",\"transactionStatus\":\"capturedPendingSettlement\",\"order\":{\"invoiceNumber\":\""
            + AuthorizeNetSamples.Reference + "\"},\"authAmount\":\"10.50\",\"profile\":{\"customerProfileId\":\""
            + AuthorizeNetSamples.CustomerProfileId + "\",\"customerPaymentProfileId\":\""
            + AuthorizeNetSamples.PaymentProfileId + "\"}},\"messages\":{\"resultCode\":\"Ok\",\"message\":"
            + "[{\"code\":\"I00001\",\"text\":\"Successful.\"}]}}");
        harness.Handler.Reply(AuthorizeNetRequests.GetCustomerProfileRequest, AuthorizeNetSamples.CustomerProfile());

        var result = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(AuthorizeNetSamples.PaymentProfileId, result.SavedMethod?.MethodRef);
        Assert.Equal("1111", result.SavedMethod?.Last4);
    }
}
