using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>A full refund of a payment that has not settled yet is a void: it is cancelled before the payer is
/// charged, a retry gets the same answer, and a partial refund still waits for the settlement.</summary>
public sealed class AuthorizeNetVoidTests
{
    /// <summary>The key the plugin keeps the captured transaction of the sample payment under.</summary>
    private const string LedgerKey = "authorizenet:transaction:" + AuthorizeNetSamples.Reference;

    /// <summary>A refund of the whole 10.50 the sample payment holds, nothing refunded before.</summary>
    private static readonly RefundInstruction FullRefund = new(AuthorizeNetSamples.Reference, 1050, "refund-1", 0);

    /// <summary>Builds a harness for a payment the plugin has already seen paid, whose lists hold no refund.</summary>
    /// <param name="status">The status word the details of the payment carry.</param>
    /// <returns>The harness.</returns>
    private static async Task<GatewayHarness> HarnessForAPaymentAsync(string status)
    {
        var harness = new GatewayHarness();
        await harness.Store.SetAsync(LedgerKey, AuthorizeNetSamples.TransactionId, CancellationToken.None);
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetSamples.Details(status));
        return harness;
    }

    /// <summary>A full refund of a captured payment that has not settled voids it, with nothing but the transaction it
    /// cancels, and answers that transaction's id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FullRefundOfAnUnsettledPayment_VoidsIt()
    {
        var harness = await HarnessForAPaymentAsync("capturedPendingSettlement");
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.VoidApproved());

        var reference = await harness.Gateway.RefundAsync(FullRefund, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.TransactionId, reference);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.CreateTransactionRequest).Content();
        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "refTransId" },
            transaction.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("voidTransaction", transaction.GetProperty("transactionType").GetString());
        Assert.Equal(AuthorizeNetSamples.TransactionId, transaction.GetProperty("refTransId").GetString());
    }

    /// <summary>A retry after the void went through finds the payment voided, answers the same reference and sends
    /// nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RetryOfAVoidThatWentThrough_AnswersTheSameAndSendsNothing()
    {
        var harness = await HarnessForAPaymentAsync("voided");

        var reference = await harness.Gateway.RefundAsync(FullRefund, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.TransactionId, reference);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>A part of an unsettled payment, or a refund after an earlier one, is not a void and waits for the
    /// settlement; nothing is sent.</summary>
    /// <param name="amountMinor">The amount asked for.</param>
    /// <param name="alreadyRefundedMinor">What the host has refunded before.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(500, 0)]
    [InlineData(550, 500)]
    public async Task RefundAsync_PartialRefundOfAnUnsettledPayment_IsRefused(
        long amountMinor, long alreadyRefundedMinor)
    {
        var harness = await HarnessForAPaymentAsync("capturedPendingSettlement");

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(
            FullRefund with { AmountMinor = amountMinor, AlreadyRefundedMinor = alreadyRefundedMinor },
            CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>A payment that was voided is only ever answered for a full refund; a part of it is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_PartialRefundOfAVoidedPayment_IsRefused()
    {
        var harness = await HarnessForAPaymentAsync("voided");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(FullRefund with { AmountMinor = 500 }, CancellationToken.None));
    }

    /// <summary>A void Authorize.Net does not approve is raised with its code only, never reported as done.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_VoidThatWasNotApproved_IsRaised()
    {
        var harness = await HarnessForAPaymentAsync("capturedPendingSettlement");
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundRefused("16"));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.RefundAsync(FullRefund, CancellationToken.None));

        Assert.Equal("16", ex.Code);
        Assert.Equal(AuthorizeNetRefusal.NotFound, ex.Refusal);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A payment voided after it was kept reads as declined, never as the paid it once was: the kept entry
    /// only points at the transaction, and the details decide.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaymentVoidedAfterItWasKept_IsDeclined()
    {
        var harness = await HarnessForAPaymentAsync("voided");

        var status = await harness.Gateway.GetStatusAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, status.State);
        Assert.Null(status.TransactionId);
    }
}
