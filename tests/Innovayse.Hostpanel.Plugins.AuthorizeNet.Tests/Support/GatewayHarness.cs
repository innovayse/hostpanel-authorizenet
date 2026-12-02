using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>A gateway wired to the fake Authorize.Net with sandbox-mode settings, ready for one test.</summary>
internal sealed class GatewayHarness
{
    /// <summary>The sandbox login id every harness is configured with; tests assert it never leaks.</summary>
    public const string SandboxLoginId = "sandbox-login-synthetic";

    /// <summary>The sandbox transaction key every harness is configured with; tests assert it never leaks.</summary>
    public const string SandboxKey = "sandbox-key-synthetic-123";

    /// <summary>The production login id every harness is configured with; tests assert it never leaks.</summary>
    public const string ProductionLoginId = "production-login-synthetic";

    /// <summary>The production transaction key every harness is configured with; tests assert it never leaks.</summary>
    public const string ProductionKey = "production-key-synthetic-456";

    /// <summary>The sandbox Signature Key every harness is configured with; it signs the sample webhooks.</summary>
    public const string SandboxSignatureKey = "sandbox-signature-synthetic-789";

    /// <summary>The production Signature Key every harness is configured with.</summary>
    public const string ProductionSignatureKey = "production-signature-synthetic-012";

    /// <summary>Initializes the harness.</summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(AuthorizeNetConfigKeys.SandboxLoginId)] = SandboxLoginId,
            [Key(AuthorizeNetConfigKeys.SandboxTransactionKey)] = SandboxKey,
            [Key(AuthorizeNetConfigKeys.ProductionLoginId)] = ProductionLoginId,
            [Key(AuthorizeNetConfigKeys.ProductionTransactionKey)] = ProductionKey,
            [Key(AuthorizeNetConfigKeys.SandboxSignatureKey)] = SandboxSignatureKey,
            [Key(AuthorizeNetConfigKeys.ProductionSignatureKey)] = ProductionSignatureKey,
            [Key(AuthorizeNetConfigKeys.Mode)] = "sandbox",
            [Key(AuthorizeNetConfigKeys.Currency)] = "USD",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new AuthorizeNetPaymentGateway(configuration, Logger, new HttpClient(Handler), Store,
            new FixedTimeProvider());
    }

    /// <summary>Gets the fake Authorize.Net the gateway talks to.</summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>Gets the plugin store the gateway keeps its transactions in.</summary>
    public FakePluginStore Store { get; } = new();

    /// <summary>Gets the logger that keeps every line the gateway writes.</summary>
    public CapturingLogger<AuthorizeNetPaymentGateway> Logger { get; } = new();

    /// <summary>Gets the gateway under test.</summary>
    public AuthorizeNetPaymentGateway Gateway { get; }

    /// <summary>Builds the full configuration key of a setting, the way the SDK base class reads it.</summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{AuthorizeNetPaymentGateway.PluginId}:{name}";
    }
}
