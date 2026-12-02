using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>
/// The webhook: a signed payment event only asks the host to read the order, and nothing else ever does, so a delivery
/// can never settle a payment. The notification names the transaction and not the invoice number, so the plugin reads
/// the transaction at Authorize.Net to learn the order.
/// </summary>
public sealed class AuthorizeNetWebhookTests
{
    /// <summary>The start of the body of a payment event, up to its payload.</summary>
    private const string PaymentEvent = "{\"eventType\":\"net.authorize.payment.authcapture.created\",";

    /// <summary>Reads the text of a raw reply.</summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>Delivers a body signed with the sandbox key of the harness, as the host would.</summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The request body.</param>
    /// <param name="host">The host facts of the call.</param>
    /// <returns>The reply.</returns>
    private static Task<PluginReply> DeliverAsync(GatewayHarness harness, string body, IPluginHostApi host)
    {
        var call = AuthorizeNetWebhookSamples.Delivery(body, [AuthorizeNetWebhookSamples.Sign(body)], host);
        return harness.Gateway.HandleAsync(call, CancellationToken.None);
    }

    /// <summary>Makes the fake Authorize.Net answer the transaction details of the sample payment.</summary>
    /// <param name="harness">The harness.</param>
    private static void AnswerTheSamplePayment(GatewayHarness harness)
    {
        harness.Handler.Reply(
            AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetSamples.Details("settledSuccessfully"));
    }

    /// <summary>A signed payment event reads the transaction once, asks the host to read the order once with its
    /// invoice number, and is acknowledged with a plain 200 and nothing logged or stored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedPaymentEvent_AsksTheHostToReadTheOrderOnce()
    {
        var harness = new GatewayHarness();
        AnswerTheSamplePayment(harness);
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Equal("text/plain; charset=utf-8", reply.ContentType);
        Assert.Equal(new[] { AuthorizeNetSamples.Reference }, host.Requested);
        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal(AuthorizeNetRequests.TransactionDetailsRequest, request.Root);
        Assert.Equal(0, harness.Store.Writes);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>A delivery sent again, as Authorize.Net does until it gets a 200, is handled the same each time: it
    /// only
    /// asks the host to read the same order again, which changes nothing, and no payment is ever settled by
    /// it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_TheSameDeliveryRepeated_IsAcknowledgedEachTimeAndSettlesNothing()
    {
        var harness = new GatewayHarness();
        AnswerTheSamplePayment(harness);
        var host = new RecordingPaymentHost();

        var first = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);
        var second = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);

        Assert.Equal((int)HttpStatusCode.OK, first.Status);
        Assert.Equal((int)HttpStatusCode.OK, second.Status);
        Assert.Equal(new[] { AuthorizeNetSamples.Reference, AuthorizeNetSamples.Reference }, host.Requested);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.UnsettledListRequest));
        Assert.Equal(0, harness.Store.Writes);
    }

    /// <summary>A missing signature, one made with another key, one of another body, a bare digest and one sent twice
    /// are refused with a plain answer that reveals nothing, and neither Authorize.Net nor the host is asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnUnsignedOrBadlySignedRequest_IsRefusedAndAsksNothing()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var body = AuthorizeNetWebhookSamples.Body();
        var signature = AuthorizeNetWebhookSamples.Sign(body);
        var calls = new[]
        {
            AuthorizeNetWebhookSamples.Delivery(body, [], host),
            AuthorizeNetWebhookSamples.Delivery(body, [AuthorizeNetWebhookSamples.Sign(body, "other-key")], host),
            AuthorizeNetWebhookSamples.Delivery(body, [AuthorizeNetWebhookSamples.Sign(body + " ")], host),
            AuthorizeNetWebhookSamples.Delivery(body, [signature["sha512=".Length..]], host),
            AuthorizeNetWebhookSamples.Delivery(body, [signature, signature], host),
            AuthorizeNetWebhookSamples.Delivery(
                body, [AuthorizeNetWebhookSamples.Sign(body, GatewayHarness.ProductionSignatureKey)], host),
        };

        foreach (var call in calls)
        {
            var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

            Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
            Assert.Equal("Invalid webhook", TextOf(reply));
        }

        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
        Assert.All(harness.Logger.Entries, entry => Assert.Equal(LogLevel.Warning, entry.Level));
        Assert.DoesNotContain(
            harness.Logger.Entries,
            entry => entry.Message.Contains(GatewayHarness.SandboxSignatureKey, StringComparison.Ordinal));
    }

    /// <summary>The signature header is found whatever the case of its name, and the digest in lower case is
    /// accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_TheHeaderNameInAnotherCase_IsStillFound()
    {
        var harness = new GatewayHarness();
        AnswerTheSamplePayment(harness);
        var host = new RecordingPaymentHost();
        var body = AuthorizeNetWebhookSamples.Body();
        var lower = "sha512=" + AuthorizeNetWebhookSamples.Sign(body)["sha512=".Length..].ToLowerInvariant();
        var call = AuthorizeNetWebhookSamples.Delivery(body, [lower], host);
        var renamed = new PluginCall
        {
            Area = call.Area,
            Method = call.Method,
            Route = call.Route,
            Language = call.Language,
            Caller = call.Caller,
            Host = call.Host,
            Store = call.Store,
            Headers = new Dictionary<string, IReadOnlyList<string>> { ["x-anet-signature"] = [lower] },
            Body = call.Body,
            ContentType = call.ContentType,
        };

        var reply = await harness.Gateway.HandleAsync(renamed, CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal(new[] { AuthorizeNetSamples.Reference }, host.Requested);
    }

    /// <summary>In production mode the production Signature Key verifies, and the sandbox key does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_InProductionMode_UsesTheProductionSignatureKeyOnly()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Mode] = "production" });
        AnswerTheSamplePayment(harness);
        var host = new RecordingPaymentHost();
        var body = AuthorizeNetWebhookSamples.Body();

        var refused = await DeliverAsync(harness, body, host);
        var accepted = await harness.Gateway.HandleAsync(
            AuthorizeNetWebhookSamples.Delivery(
                body, [AuthorizeNetWebhookSamples.Sign(body, GatewayHarness.ProductionSignatureKey)], host),
            CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.BadRequest, refused.Status);
        Assert.Equal((int)HttpStatusCode.OK, accepted.Status);
        Assert.Equal("api.authorize.net", Assert.Single(harness.Handler.Requests).Host);
        Assert.Equal(new[] { AuthorizeNetSamples.Reference }, host.Requested);
    }

    /// <summary>A plugin with no Signature Key for its mode, or with an unreadable mode, can verify nothing, so it
    /// refuses
    /// every delivery.</summary>
    /// <param name="setting">The setting to clear.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(AuthorizeNetConfigKeys.SandboxSignatureKey)]
    [InlineData(AuthorizeNetConfigKeys.Mode)]
    public async Task HandleAsync_NoSignatureKey_RefusesEveryDelivery(string setting)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [setting] = null });
        var host = new RecordingPaymentHost();
        var body = AuthorizeNetWebhookSamples.Body();
        var signature = AuthorizeNetWebhookSamples.Sign(body, string.Empty);
        var call = AuthorizeNetWebhookSamples.Delivery(body, [signature], host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A signed event the plugin does not act on, and a signed payment event that names no usable transaction,
    /// is acknowledged and asks nobody anything.</summary>
    /// <param name="body">The signed body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"eventType\":\"net.authorize.customer.created\",\"payload\":{\"entityName\":\"customerProfile\"}}")]
    [InlineData(PaymentEvent + "\"payload\":{\"entityName\":\"transaction\"}}")]
    [InlineData(PaymentEvent + "\"payload\":{\"id\":\"abc\",\"entityName\":\"transaction\"}}")]
    [InlineData(PaymentEvent + "\"webhookId\":\"none\"}")]
    public async Task HandleAsync_SignedEventNotActedOn_IsAcknowledgedAndAsksNothing(string body)
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, body, host);

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A transaction that was not made under a payment reference of this plugin, and an answer that is for
    /// another transaction than the one asked about, are acknowledged and ask the host nothing.</summary>
    /// <param name="invoiceNumber">The invoice number of the answer.</param>
    /// <param name="id">The transaction id of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("INV 12", AuthorizeNetSamples.TransactionId)]
    [InlineData("", AuthorizeNetSamples.TransactionId)]
    [InlineData(AuthorizeNetSamples.Reference, "2149186961")]
    public async Task HandleAsync_ATransactionThatIsNotThisPluginsPayment_IsAcknowledgedAndAsksNothing(
        string invoiceNumber, string id)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully", invoiceNumber: invoiceNumber, id: id));
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>When Authorize.Net cannot be reached or refuses the read, the delivery is answered with 503 so
    /// Authorize.Net sends it again, the host is not asked, and nothing secret or vendor text is logged.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnUnreachableVendor_IsAnsweredWithAnInvitationToTryAgain()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(
            AuthorizeNetRequests.TransactionDetailsRequest, new HttpRequestException(AuthorizeNetSamples.Detail));
        harness.Handler.Reply(
            AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetSamples.Details("settledSuccessfully"));
        var host = new RecordingPaymentHost();

        var first = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);
        var again = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);

        Assert.Equal((int)HttpStatusCode.ServiceUnavailable, first.Status);
        Assert.Equal("Try again later", TextOf(first));
        Assert.Equal((int)HttpStatusCode.OK, again.Status);
        Assert.Equal(new[] { AuthorizeNetSamples.Reference }, host.Requested);
        var logged = string.Join('\n', harness.Logger.Entries.Select(e => e.Message));
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, logged, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxSignatureKey, logged, StringComparison.Ordinal);
    }

    /// <summary>Credentials that are not saved make the read impossible: the delivery is answered with 503 and the host
    /// is not asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_MissingCredentials_IsAnsweredWithAnInvitationToTryAgain()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.SandboxTransactionKey] = null });
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), host);

        Assert.Equal((int)HttpStatusCode.ServiceUnavailable, reply.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A signed body that is not an event is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedBodyThatIsNotAnEvent_IsRefused()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, "not json", host);

        Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>A host without the payment capability still gets a plain acknowledgement, because the host reads
    /// pending
    /// orders on its own schedule, and Authorize.Net is not asked for nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentCapability_StillGetsAnAcknowledgement()
    {
        var harness = new GatewayHarness();

        var reply = await DeliverAsync(harness, AuthorizeNetWebhookSamples.Body(), new PlainPluginHost());

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A body over the bound is refused before it is hashed, and a call that is not the declared callback
    /// route
    /// is a problem, not a delivery.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OversizedBodyOrAnotherRoute_IsNotAccepted()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var oversized = new string('a', AuthorizeNetWebhookEndpoint.MaxBodyBytes + 1);
        var tooBig = AuthorizeNetWebhookSamples.Delivery(
            oversized, [AuthorizeNetWebhookSamples.Sign(oversized)], host);
        var body = AuthorizeNetWebhookSamples.Body();
        var elsewhere = AuthorizeNetWebhookSamples.Delivery(
            body, [AuthorizeNetWebhookSamples.Sign(body)], host, PluginArea.Client, "/other");

        var big = await harness.Gateway.HandleAsync(tooBig, CancellationToken.None);
        var other = await harness.Gateway.HandleAsync(elsewhere, CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.BadRequest, big.Status);
        Assert.Equal(PluginReplyKind.Problem, other.Kind);
        Assert.Equal((int)HttpStatusCode.NotFound, other.Status);
        Assert.Empty(host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }
}
