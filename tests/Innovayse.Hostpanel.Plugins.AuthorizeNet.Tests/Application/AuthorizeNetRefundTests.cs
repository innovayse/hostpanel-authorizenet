using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>Refunds: only a settled card payment, safe to retry under the host's refund id, and nothing sent on a
/// doubt.</summary>
public sealed class AuthorizeNetRefundTests
{
    /// <summary>The key the plugin keeps the captured transaction of the sample payment under.</summary>
    private const string LedgerKey = "authorizenet:transaction:" + AuthorizeNetSamples.Reference;

    /// <summary>A refund of 5.50 of a payment of 10.50 of which 5.00 was refunded before, which leaves exactly
    /// 5.50.</summary>
    private static readonly RefundInstruction Instruction = new(AuthorizeNetSamples.Reference, 550, "refund-1", 500);

    /// <summary>Builds a harness for a payment the plugin has already seen paid, whose lists hold no refund
    /// yet.</summary>
    /// <param name="details">The answer to the details request of the payment.</param>
    /// <param name="unsettled">The answer to the first read of the unsettled list, which is the look for an earlier
    /// refund; empty when <see langword="null"/>.</param>
    /// <returns>The harness.</returns>
    private static async Task<GatewayHarness> HarnessForAPaymentAsync(string details, string? unsettled = null)
    {
        var harness = new GatewayHarness();
        await harness.Store.SetAsync(LedgerKey, AuthorizeNetSamples.TransactionId, CancellationToken.None);
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            unsettled ?? AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, details);
        return harness;
    }

    /// <summary>Asserts that no refund was sent.</summary>
    /// <param name="harness">The harness.</param>
    private static void AssertNothingSent(GatewayHarness harness)
    {
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>A settled card payment is refunded against its own transaction with the last four digits, the exact
    /// amount and the refund's invoice number.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundsASettledCardPayment()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        var reference = await harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.CreateTransactionRequest).Content();
        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "payment", "refTransId", "order" },
            transaction.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("refundTransaction", transaction.GetProperty("transactionType").GetString());
        Assert.Equal("5.50", transaction.GetProperty("amount").GetString());
        Assert.Equal("USD", transaction.GetProperty("currencyCode").GetString());
        Assert.Equal("1111",
            transaction.GetProperty("payment").GetProperty("creditCard").GetProperty("cardNumber").GetString());
        Assert.Equal("XXXX",
            transaction.GetProperty("payment").GetProperty("creditCard").GetProperty("expirationDate").GetString());
        Assert.Equal(AuthorizeNetSamples.TransactionId, transaction.GetProperty("refTransId").GetString());
        Assert.Equal(AuthorizeNetReferences.ForRefund("refund-1"),
            transaction.GetProperty("order").GetProperty("invoiceNumber").GetString());
    }

    /// <summary>A payment the plugin has not seen paid is found through the lists before it is refunded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FindsThePaymentThroughTheListsWhenItIsNotKept()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(
            AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1, AuthorizeNetSamples.Line("settledSuccessfully")));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        var reference = await harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        Assert.Equal(1, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>The transaction id the host holds is used as it is: the payment is not looked up again in the lists,
    /// only the earlier refund is, and the refund goes against that transaction.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_UsesTheTransactionIdTheHostHolds()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        var reference = await harness.Gateway.RefundAsync(
            Instruction with { TransactionId = AuthorizeNetSamples.TransactionId }, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        Assert.Equal(1, harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest));
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.CreateTransactionRequest).Content();
        Assert.Equal(
            AuthorizeNetSamples.TransactionId,
            content.RootElement.GetProperty("transactionRequest").GetProperty("refTransId").GetString());
    }

    /// <summary>A transaction id of the host that belongs to another order is refused and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesATransactionIdOfAnotherOrder()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully", invoiceNumber: "OTHER-1"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => harness.Gateway.RefundAsync(
            Instruction with { TransactionId = AuthorizeNetSamples.TransactionId }, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>A host transaction id that is not a transaction id is ignored and the payment is looked up as when the
    /// host holds none.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_LooksTheTransactionUpWhenTheHostIdIsNotUsable()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        var reference = await harness.Gateway.RefundAsync(
            Instruction with { TransactionId = "not-an-id" }, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.CreateTransactionRequest).Content();
        Assert.Equal(
            AuthorizeNetSamples.TransactionId,
            content.RootElement.GetProperty("transactionRequest").GetProperty("refTransId").GetString());
    }

    /// <summary>A retry of a refund that already happened answers the reference of the earlier one and sends
    /// nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswersTheEarlierRefundOnARetry()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(
                1,
                AuthorizeNetSamples.Line("refundPendingSettlement", AuthorizeNetReferences.ForRefund("refund-1"),
                    AuthorizeNetSamples.RefundTransactionId)));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        var reference = await harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        AssertNothingSent(harness);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.TransactionDetailsRequest));
    }

    /// <summary>A refund that settled since is found in its batch just the same.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_FindsTheEarlierRefundInASettledBatch()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList("888"));
        harness.Handler.Reply(
            AuthorizeNetRequests.BatchTransactionsRequest,
            AuthorizeNetSamples.TransactionList(
                1,
                AuthorizeNetSamples.Line("refundSettledSuccessfully", AuthorizeNetReferences.ForRefund("refund-1"),
                    AuthorizeNetSamples.RefundTransactionId)));

        var reference = await harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        AssertNothingSent(harness);
    }

    /// <summary>A refund under another refund id is a new refund even when an earlier one for the same payment
    /// exists.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SendsARefundUnderANewRefundId()
    {
        var earlier = AuthorizeNetSamples.TransactionList(
            1,
            AuthorizeNetSamples.Line("refundPendingSettlement", AuthorizeNetReferences.ForRefund("refund-0"),
                "2149186900"));
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"), earlier);
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        var reference = await harness.Gateway.RefundAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.RefundTransactionId, reference);
        Assert.Equal(1, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>The overload without a refund id gives every call its own, so two refunds of one amount are both
    /// made.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundIdMakesEveryCallItsOwn()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundApproved());

        await harness.Gateway.RefundAsync(AuthorizeNetSamples.Reference, 100, CancellationToken.None);
        await harness.Gateway.RefundAsync(AuthorizeNetSamples.Reference, 100, CancellationToken.None);

        var invoiceNumbers = new List<string?>();
        foreach (
            var request in harness.Handler.Requests.Where(r => r.Root == AuthorizeNetRequests.CreateTransactionRequest))
        {
            using var content = request.Content();
            invoiceNumbers.Add(
                content.RootElement.GetProperty("transactionRequest").GetProperty("order").GetProperty(
                "invoiceNumber").GetString());
        }

        Assert.Equal(2, invoiceNumbers.Count);
        Assert.NotEqual(invoiceNumbers[0], invoiceNumbers[1]);
    }

    /// <summary>A payment nobody has paid is not refunded, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAPaymentThatIsNotPaid()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>A payment that is captured but has not settled cannot be refunded yet, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAPaymentThatHasNotSettled()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("capturedPendingSettlement"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>A refund for more than the payment still holds is refused, and the exact remainder is not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesMoreThanThePaymentStillHolds()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction with { AmountMinor = 551 }, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>A payment whose amount cannot be read is not refunded, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAPaymentWhoseAmountCannotBeRead()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully", amount: null));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>A payment that was not made by card is not refunded by this plugin, and nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAPaymentThatWasNotMadeByCard()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully", card: null));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>An answer for another payment is never refunded.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAnAnswerForAnotherPayment()
    {
        var harness = await HarnessForAPaymentAsync(
            AuthorizeNetSamples.Details("settledSuccessfully", invoiceNumber: "OTHER-1"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
    }

    /// <summary>When the lists cannot be read the retry cannot be told from a new refund, so the failure is raised and
    /// nothing is sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_SendsNothingWhenTheLookupFails()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"),
            AuthorizeNetSamples.Error("E00007"));

        await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        AssertNothingSent(harness);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.TransactionDetailsRequest));
    }

    /// <summary>A refund Authorize.Net does not approve is raised with its code only and never reported as
    /// done.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesARefundThatWasNotApproved()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.RefundRefused("54"));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        Assert.Equal("54", ex.Code);
        Assert.Equal(AuthorizeNetRefusal.NotRefundable, ex.Refusal);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>An approved refund without a usable transaction id is raised, because the reference of the refund is
    /// not known.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RaisesAnApprovedRefundWithoutAnId()
    {
        var harness = await HarnessForAPaymentAsync(AuthorizeNetSamples.Details("settledSuccessfully"));
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest,
            AuthorizeNetSamples.RefundApproved(id: null));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.RefundAsync(Instruction, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.UnusableAnswer, ex.Kind);
    }

    /// <summary>A refund the host should never ask for is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefusesAnInstructionThatIsNotUsable()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction with { AmountMinor = 0 }, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(Instruction with { AlreadyRefundedMinor = -1 }, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(Instruction with { RefundId = " " }, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(Instruction with { GatewayOrderId = "a b" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
