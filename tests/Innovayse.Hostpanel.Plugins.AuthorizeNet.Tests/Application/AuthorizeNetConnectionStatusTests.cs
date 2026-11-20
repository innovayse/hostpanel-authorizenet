using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>The status the admin's Test Connection reads: it makes a real authenticated call, so wrong credentials
/// never show as healthy, and it compares the account with the settings.</summary>
public sealed class AuthorizeNetConnectionStatusTests
{
    /// <summary>Reads the status of a harness through the SDK interface the host uses.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The report.</returns>
    private static Task<PluginStatusReport> StatusOfAsync(GatewayHarness harness)
    {
        return ((IPluginStatus)harness.Gateway).GetStatusAsync(CancellationToken.None);
    }

    /// <summary>An account that accepts the currency is healthy, and the call carries the credentials of the
    /// mode.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AccountThatAcceptsTheCurrency_IsHealthy()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(true, "USD", "EUR"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("apitest.authorize.net", sent.Host);
        Assert.Contains(GatewayHarness.SandboxLoginId, sent.Body, StringComparison.Ordinal);
    }

    /// <summary>An account that does not accept the configured currency is degraded and says which one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AccountWithoutTheCurrency_IsDegraded()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(true, "EUR"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Contains("USD", report.Detail, StringComparison.Ordinal);
    }

    /// <summary>An account that names no currencies is not judged on them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AccountThatNamesNoCurrency_IsHealthy()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(true));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
    }

    /// <summary>Production mode against an account in test mode is degraded: no real money would move.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ProductionModeWithAnAccountInTestMode_IsDegraded()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Mode] = "production" });
        harness.Handler.Reply(
            AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(true, "USD"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Degraded, report.Health);
        Assert.Equal("api.authorize.net", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>Production mode against a live account is healthy.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ProductionModeWithALiveAccount_IsHealthy()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Mode] = "production" });
        harness.Handler.Reply(
            AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(false, "USD"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Healthy, report.Health);
    }

    /// <summary>Refused credentials are unavailable, and the detail repeats no key and no vendor text.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_RefusedCredentials_AreUnavailableWithoutLeaking()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.Error("E00007"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, report.Detail, StringComparison.Ordinal);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, report.Detail, StringComparison.Ordinal);
    }

    /// <summary>An answer that does not say whether the account is in test mode is not relied on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_AnswerWithoutTheMode_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetSamples.MerchantDetails(null, "USD"));

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
    }

    /// <summary>A failing connection is unavailable.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_FailureStatus_IsUnavailable()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.MerchantDetailsRequest, "{}", HttpStatusCode.ServiceUnavailable);

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
    }

    /// <summary>A missing or empty setting is unavailable and names the setting, and no call is made.</summary>
    /// <param name="key">The setting to take away.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(AuthorizeNetConfigKeys.SandboxTransactionKey)]
    [InlineData(AuthorizeNetConfigKeys.Mode)]
    [InlineData(AuthorizeNetConfigKeys.Currency)]
    public async Task GetStatusAsync_MissingSetting_IsUnavailableWithoutACall(string key)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [key] = null });

        var report = await StatusOfAsync(harness);

        Assert.Equal(PluginHealth.Unavailable, report.Health);
        Assert.Contains(key, report.Detail, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }
}
