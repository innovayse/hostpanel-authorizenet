using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>Starting a payment: what is sent to Authorize.Net, what the payer is sent to, and what is
/// refused.</summary>
public sealed class AuthorizeNetCreatePaymentTests
{
    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction = new(AuthorizeNetSamples.Reference, 1050,
        "https://shop.example.test/back", "Invoice 12", "en");

    /// <summary>The payer is sent to the sandbox payment page with the encoded token, and the order number is the
    /// gateway order id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReturnsTheSandboxPaymentPage()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.Reference, session.GatewayOrderId);
        Assert.Equal(PaymentSessionKind.FormPost, session.Kind);
        Assert.Equal("https://test.authorize.net/payment/payment", session.RedirectUrl);
        var form = Assert.IsType<PaymentFormPost>(session.FormPost);
        Assert.Equal(session.RedirectUrl, form.Action);
        var field = Assert.Single(form.Fields);
        Assert.Equal("token", field.Key);
        Assert.Equal(AuthorizeNetSamples.Token, field.Value);
        Assert.Equal("apitest.authorize.net", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>In production mode the call goes to the production API with the production credentials only, and the
    /// payer to the production page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InProductionModeUsesTheProductionEnvironmentOnly()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Mode] = "production" });
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        var request = Assert.Single(harness.Handler.Requests);
        Assert.Equal("api.authorize.net", request.Host);
        Assert.Equal("https://accept.authorize.net/payment/payment", session.FormPost?.Action);
        Assert.Contains(GatewayHarness.ProductionLoginId, request.Body, StringComparison.Ordinal);
        Assert.Contains(GatewayHarness.ProductionKey, request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxLoginId, request.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, request.Body, StringComparison.Ordinal);
    }

    /// <summary>The request starts with the credentials and carries the capture, the exact amount, the currency, the
    /// invoice number and the return address.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheOrderInSchemaOrder()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var content = Assert.Single(harness.Handler.Requests).Content();
        var root = content.RootElement;
        Assert.Equal(
            new[] { "merchantAuthentication", "transactionRequest", "hostedPaymentSettings" },
            root.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(GatewayHarness.SandboxLoginId,
            root.GetProperty("merchantAuthentication").GetProperty("name").GetString());
        Assert.Equal(GatewayHarness.SandboxKey,
            root.GetProperty("merchantAuthentication").GetProperty("transactionKey").GetString());

        var transaction = root.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "order" },
            transaction.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal("authCaptureTransaction", transaction.GetProperty("transactionType").GetString());
        Assert.Equal("10.50", transaction.GetProperty("amount").GetString());
        Assert.Equal("USD", transaction.GetProperty("currencyCode").GetString());
        Assert.Equal(AuthorizeNetSamples.Reference,
            transaction.GetProperty("order").GetProperty("invoiceNumber").GetString());
        Assert.Equal("Invoice 12", transaction.GetProperty("order").GetProperty("description").GetString());

        var setting = root.GetProperty("hostedPaymentSettings").GetProperty("setting")[0];
        Assert.Equal("hostedPaymentReturnOptions", setting.GetProperty("settingName").GetString());
        using var options = JsonDocument.Parse(setting.GetProperty("settingValue").GetString() ?? string.Empty);
        Assert.Equal("https://shop.example.test/back", options.RootElement.GetProperty("url").GetString());
        Assert.Equal("https://shop.example.test/back", options.RootElement.GetProperty("cancelUrl").GetString());
    }

    /// <summary>The configured currency is the one sent, and a description that is too long is cut to what
    /// Authorize.Net accepts.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SendsTheConfiguredCurrencyAndACutDescription()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Currency] = "EUR" });
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = new string('d', 300) },
            CancellationToken.None);

        using var content = Assert.Single(harness.Handler.Requests).Content();
        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal("EUR", transaction.GetProperty("currencyCode").GetString());
        Assert.Equal(255, transaction.GetProperty("order").GetProperty("description").GetString()?.Length);
    }

    /// <summary>An answer that starts with the byte order mark is read like any other.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ReadsAnAnswerWithAByteOrderMark()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage(),
            byteOrderMark: true);

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.Reference, session.GatewayOrderId);
    }

    /// <summary>An order number Authorize.Net would not keep as an invoice number is refused before any call.</summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("123456789012345678901")]
    [InlineData("INV 12")]
    [InlineData("")]
    public async Task CreatePaymentAsync_RefusesAnOrderNumberThatIsNotAnInvoiceNumber(string orderNumber)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { OrderNumber = orderNumber },
                CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A return address that is not https is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAReturnUrlThatIsNotHttps()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { ReturnUrl = "http://shop.example.test/back" },
                CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>An amount that is not above zero is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnAmountThatIsNotPositive()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { AmountMinor = 0 }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A refusal by Authorize.Net is raised with its code only, and reveals no credential, no token and none
    /// of its free text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RaisesARefusalWithoutLeaking()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.Error("E00007"));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal("E00007", ex.Code);
        Assert.Equal(AuthorizeNetRefusal.Credentials, ex.Refusal);
        var everything = ex + string.Join('\n', harness.Logger.Entries.Select(e => e.Message));
        Assert.DoesNotContain(GatewayHarness.SandboxLoginId, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, everything, StringComparison.Ordinal);
    }

    /// <summary>An answer without a token is a failure, never an empty payment page.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RefusesAnAnswerWithoutAToken()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage(token: null));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.UnusableAnswer, ex.Kind);
    }

    /// <summary>A retry of a creation the host did not see the answer of asks for a new form token under the same
    /// invoice
    /// number and returns the same gateway order id. Authorize.Net makes a transaction only when the payer submits the
    /// payment form, so a retried creation creates nothing twice: the plugin keeps no state, reads none, and every
    /// token is for the one order.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ARetriedCreation_AsksForANewTokenForTheSameOrderAndKeepsNoState()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage("SECONDTOKEN="));

        var first = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        var retry = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.Reference, first.GatewayOrderId);
        Assert.Equal(first.GatewayOrderId, retry.GatewayOrderId);
        Assert.Equal(first.RedirectUrl, retry.RedirectUrl);
        Assert.Equal("SECONDTOKEN=", Assert.Single(retry.FormPost?.Fields ?? []).Value);
        Assert.Equal(2, harness.Handler.Count(AuthorizeNetRequests.HostedPageRequest));
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
        Assert.All(harness.Handler.Requests, request =>
        {
            using var content = request.Content();
            Assert.Equal(
                AuthorizeNetSamples.Reference,
                content.RootElement.GetProperty("transactionRequest").GetProperty("order")
                    .GetProperty("invoiceNumber").GetString());
        });
        Assert.Equal(0, harness.Store.Writes);
    }

    /// <summary>A vendor that cannot be reached fails the creation with a typed failure that says nothing of the
    /// vendor's
    /// text or the credentials, creates no session, and a retry once the vendor is back succeeds.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AnUnreachableVendor_FailsWithoutLeakingAndTheRetrySucceeds()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(
            AuthorizeNetRequests.HostedPageRequest, new HttpRequestException(AuthorizeNetSamples.Detail));
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
        var retry = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal(AuthorizeNetFailureKind.Unreachable, ex.Kind);
        Assert.Null(ex.HttpStatus);
        var everything = ex + string.Join('\n', harness.Logger.Entries.Select(e => e.Message));
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxLoginId, everything, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, everything, StringComparison.Ordinal);
        Assert.Equal(AuthorizeNetSamples.Reference, retry.GatewayOrderId);
        Assert.Equal(2, harness.Handler.Count(AuthorizeNetRequests.HostedPageRequest));
    }
}
