using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>The settings: the mode and the credentials of each environment fail closed, and the currency is read
/// once.</summary>
public sealed class AuthorizeNetConfigurationTests
{
    /// <summary>A payment instruction the host would send.</summary>
    private static readonly PaymentInstruction Instruction = new(AuthorizeNetSamples.Reference, 1050,
        "https://shop.example.test/back", null, null);

    /// <summary>Builds a harness with one setting replaced.</summary>
    /// <param name="key">The setting key.</param>
    /// <param name="value">The value; <see langword="null"/> removes the setting.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness With(string key, string? value)
    {
        return new GatewayHarness(new Dictionary<string, string?> { [key] = value });
    }

    /// <summary>An empty, unknown or misspelled mode is refused, so the plugin never guesses an environment.</summary>
    /// <param name="mode">The mode setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("live")]
    [InlineData("test")]
    [InlineData("sandbox,production")]
    public async Task Mode_IsRefusedWhenItIsNotSandboxOrProduction(string? mode)
    {
        var harness = With(AuthorizeNetConfigKeys.Mode, mode);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(AuthorizeNetConfigKeys.Mode, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>The mode is read without regard to case or surrounding spaces.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Mode_IsReadWithoutRegardToCaseOrSpaces()
    {
        var harness = With(AuthorizeNetConfigKeys.Mode, " Production ");
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("api.authorize.net", Assert.Single(harness.Handler.Requests).Host);
    }

    /// <summary>A missing credential of the active mode is refused naming the setting, and no credential of the other
    /// mode stands in for it.</summary>
    /// <param name="mode">The active mode.</param>
    /// <param name="missing">The setting that is left out.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("sandbox", AuthorizeNetConfigKeys.SandboxLoginId)]
    [InlineData("sandbox", AuthorizeNetConfigKeys.SandboxTransactionKey)]
    [InlineData("production", AuthorizeNetConfigKeys.ProductionLoginId)]
    [InlineData("production", AuthorizeNetConfigKeys.ProductionTransactionKey)]
    public async Task Credentials_OfTheActiveModeAreRequired(string mode, string missing)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [AuthorizeNetConfigKeys.Mode] = mode, [missing] = " " });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(missing, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.SandboxKey, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(GatewayHarness.ProductionKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Pasted credentials are trimmed before they are sent.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Credentials_AreTrimmed()
    {
        var harness = With(AuthorizeNetConfigKeys.SandboxLoginId, "  " + GatewayHarness.SandboxLoginId + " ");
        harness.Handler.Reply(AuthorizeNetRequests.HostedPageRequest, AuthorizeNetSamples.HostedPage());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var content = Assert.Single(harness.Handler.Requests).Content();
        Assert.Equal(GatewayHarness.SandboxLoginId,
            content.RootElement.GetProperty("merchantAuthentication").GetProperty("name").GetString());
    }

    /// <summary>The currency is the one configured, as the host's numeric code.</summary>
    /// <param name="setting">The currency setting.</param>
    /// <param name="numeric">The numeric code the host must see.</param>
    [Theory]
    [InlineData("USD", "840")]
    [InlineData("eur", "978")]
    [InlineData(" GBP ", "826")]
    public void CurrencyCode_IsTheConfiguredCurrency(string? setting, string numeric)
    {
        var harness = With(AuthorizeNetConfigKeys.Currency, setting);

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>A currency nobody chose is refused, like a wrong one: there is no silent default.</summary>
    /// <param name="setting">The currency setting.</param>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData(null)]
    public void CurrencyCode_RefusesAnEmptySetting(string? setting)
    {
        var harness = With(AuthorizeNetConfigKeys.Currency, setting);

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>A currency Authorize.Net does not charge in is refused.</summary>
    [Fact]
    public void CurrencyCode_RefusesAnUnsupportedCurrency()
    {
        var harness = With(AuthorizeNetConfigKeys.Currency, "JPY");

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>The gateway accepts an invoice only in its own currency.</summary>
    [Fact]
    public void AcceptsCurrency_IsTrueOnlyForTheConfiguredCurrency()
    {
        IPaymentPlugin plugin = new GatewayHarness().Gateway;

        Assert.True(plugin.AcceptsCurrency("840"));
        Assert.False(plugin.AcceptsCurrency("978"));
    }
}
