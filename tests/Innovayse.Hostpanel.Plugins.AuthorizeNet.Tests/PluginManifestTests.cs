using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Configuration;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests;

/// <summary>The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.</summary>
public sealed class PluginManifestTests
{
    /// <summary>The eight bytes every PNG file starts with.</summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Reads the manifest the way the SDK types describe it: camelCase names, enum names in any
    /// case.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the manifest copied next to the test assembly.</summary>
    /// <returns>The manifest.</returns>
    private static PluginManifest Load()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json"));
        return JsonSerializer.Deserialize<PluginManifest>(text, Options) ?? throw new InvalidOperationException(
            "The manifest is empty.");
    }

    /// <summary>The manifest declares version 2, a payment plugin, and the id the code reads its settings
    /// under.</summary>
    [Fact]
    public void Manifest_DeclaresAV2PaymentPlugin()
    {
        var manifest = Load();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(AuthorizeNetPaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.Equal("3.19.0", manifest.SdkPackageVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The manifest declares the endpoints and stored credentials capabilities and the one webhook callback route, no
    /// client or admin route and no external origin, and the gateway implements both interfaces.
    /// </summary>
    [Fact]
    public void Manifest_DeclaresTheWebhookRouteAndNothingElse()
    {
        var manifest = Load();

        Assert.Equal(
            new[] { PluginCapabilities.Endpoints, PluginCapabilities.StoredCredentials },
            manifest.Capabilities.ToArray());
        Assert.True(typeof(IStoredCredentialPlugin).IsAssignableFrom(typeof(AuthorizeNetPaymentGateway)));
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal(AuthorizeNetWebhookEndpoint.Route, route.Path);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(AuthorizeNetPaymentGateway)));
    }

    /// <summary>The webhook asks the host to read an order, which needs a host that offers the payment host
    /// API.</summary>
    [Fact]
    public void Manifest_RequiresAHostThatOffersTheOrderRead()
    {
        var minimum = Version.Parse(Load().MinHostVersion ?? string.Empty);

        Assert.True(minimum >= new Version(0, 12, 0));
    }

    /// <summary>The plugin compiles against the SDK major the host requires.</summary>
    [Fact]
    public void Plugin_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(AuthorizeNetPaymentGateway).Assembly.GetReferencedAssemblies().Single(
            name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version?.Major);
    }

    /// <summary>The entry point names the gateway class, and that class implements the payment contract.</summary>
    [Fact]
    public void Manifest_EntryPointIsThePaymentGateway()
    {
        var manifest = Load();

        var type = typeof(AuthorizeNetPaymentGateway).Assembly.GetType(manifest.EntryPoint);

        Assert.Equal(typeof(AuthorizeNetPaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>The manifest version equals the assembly version, so a release cannot ship a stale manifest.</summary>
    [Fact]
    public void Manifest_VersionMatchesTheAssembly()
    {
        var assemblyVersion = typeof(AuthorizeNetPaymentGateway).Assembly.GetName().Version;

        Assert.NotNull(assemblyVersion);
        Assert.Equal(Version.Parse(Load().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>The settings are typed: the transaction keys are secrets and the mode is a select of sandbox and
    /// production, sandbox first.</summary>
    [Fact]
    public void Manifest_DeclaresTypedSettings()
    {
        var settings = Load().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[AuthorizeNetConfigKeys.SandboxTransactionKey].Type);
        Assert.Equal(PluginSettingType.Secret, settings[AuthorizeNetConfigKeys.ProductionTransactionKey].Type);
        Assert.Equal(PluginSettingType.Secret, settings[AuthorizeNetConfigKeys.SandboxSignatureKey].Type);
        Assert.Equal(PluginSettingType.Secret, settings[AuthorizeNetConfigKeys.ProductionSignatureKey].Type);
        Assert.Equal(PluginSettingType.Text, settings[AuthorizeNetConfigKeys.SandboxLoginId].Type);
        Assert.Equal(PluginSettingType.Text, settings[AuthorizeNetConfigKeys.ProductionLoginId].Type);
        Assert.All(
            new[]
            {
                AuthorizeNetConfigKeys.SandboxLoginId,
                AuthorizeNetConfigKeys.SandboxTransactionKey,
                AuthorizeNetConfigKeys.ProductionLoginId,
                AuthorizeNetConfigKeys.ProductionTransactionKey,
                AuthorizeNetConfigKeys.SandboxSignatureKey,
                AuthorizeNetConfigKeys.ProductionSignatureKey,
            },
            key => Assert.False(settings[key].Required));

        var mode = settings[AuthorizeNetConfigKeys.Mode];
        Assert.Equal(PluginSettingType.Select, mode.Type);
        Assert.True(mode.Required);
        Assert.Equal(new[] { "sandbox", "production" }, mode.Options.Select(o => o.Value).ToArray());
        Assert.Equal("sandbox", mode.Default);

        Assert.Equal(PluginSettingType.Select, settings[AuthorizeNetConfigKeys.Currency].Type);
    }

    /// <summary>Every setting key the code reads is declared, and nothing is declared that the code ignores.</summary>
    [Fact]
    public void Manifest_DeclaresExactlyTheKeysTheCodeReads()
    {
        var declared = Load().GetSettings().Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var read = new[]
        {
            AuthorizeNetConfigKeys.SandboxLoginId,
            AuthorizeNetConfigKeys.SandboxTransactionKey,
            AuthorizeNetConfigKeys.ProductionLoginId,
            AuthorizeNetConfigKeys.ProductionTransactionKey,
            AuthorizeNetConfigKeys.SandboxSignatureKey,
            AuthorizeNetConfigKeys.ProductionSignatureKey,
            AuthorizeNetConfigKeys.Mode,
            AuthorizeNetConfigKeys.Currency,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>Every currency the select offers is one the code can convert, none is offered twice, and the default is
    /// one of them.</summary>
    [Fact]
    public void Manifest_OffersOnlyCurrenciesTheCodeCanConvert()
    {
        var currency = Load().GetSettings().Single(s => s.Key == AuthorizeNetConfigKeys.Currency);
        var offered = currency.Options.Select(o => o.Value).ToList();

        Assert.Equal(offered.Count, offered.Distinct().Count());
        Assert.All(offered, alpha => Assert.NotNull(AuthorizeNetCurrencies.FromAlpha(alpha)));
        Assert.Contains(currency.Default, offered);
    }

    /// <summary>The select defaults are real options.</summary>
    [Fact]
    public void Manifest_SelectDefaultsAreOptions()
    {
        foreach (var setting in Load().GetSettings().Where(s => s.Type == PluginSettingType.Select))
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>English, Russian and Armenian define the same keys, none of them empty.</summary>
    [Fact]
    public void Manifest_DefinesTheSameTextKeysInEveryLanguage()
    {
        var locales = Load().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>Every label and description of a setting is a text key that exists in the English locale.</summary>
    [Fact]
    public void Manifest_SettingTextsAreKeysOfTheEnglishLocale()
    {
        var manifest = Load();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// The manifest names an icon inside the package and a hex colour for the fallback block, and the icon file ships
    /// and is Authorize.Net's official app icon: a square PNG (the PNG signature and an <c>IHDR</c> chunk with equal
    /// sides of at least 32 pixels) of at most 256 KiB, so it stays readable at small sizes and on dark backgrounds,
    /// never a wide wordmark.
    /// </summary>
    [Fact]
    public void Manifest_IconIsTheOfficialSquarePngAppIconInsideThePackage()
    {
        using var manifest = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "plugin.json")));
        var icon = manifest.RootElement.GetProperty("icon").GetString() ?? string.Empty;

        Assert.Equal("assets/icon.png", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString() ?? string.Empty);

        var path = Path.Combine(AppContext.BaseDirectory, icon);
        Assert.True(File.Exists(path), "The icon named by plugin.json must ship beside the manifest.");

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.AsSpan().StartsWith(PngSignature), "The icon must be a PNG.");
        Assert.True(bytes.Length <= 256 * 1024, "The icon may be at most 256 KiB.");

        // The IHDR chunk follows the signature; its width and height are big-endian integers at bytes 16 to 23.
        var width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        Assert.Equal(width, height);
        Assert.True(width >= 32, "The icon must be at least 32 pixels on a side.");
    }
}
