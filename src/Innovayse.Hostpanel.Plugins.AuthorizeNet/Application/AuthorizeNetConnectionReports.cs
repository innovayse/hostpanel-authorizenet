using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Application;

/// <summary>
/// Turns what Authorize.Net says about the merchant account into the report the admin's Test Connection shows. The
/// sentences name a setting or a currency and never a credential or a vendor text.
/// </summary>
internal static class AuthorizeNetConnectionReports
{
    /// <summary>
    /// Judges the account against the settings. An account that does not accept the configured currency, or that is in
    /// test mode while the plugin is in production mode, works as a connection but would fail or move no money,
    /// so it is reported as degraded; anything else is healthy.
    /// </summary>
    /// <param name="mode">The mode the plugin is configured for.</param>
    /// <param name="currency">The currency the plugin is configured to charge in.</param>
    /// <param name="details">What Authorize.Net says about the account.</param>
    /// <returns>The report.</returns>
    public static PluginStatusReport For(
        AuthorizeNetMode mode, AuthorizeNetCurrency currency, AuthorizeNetMerchantDetails details)
    {
        if (details.Currencies.Count > 0
            && !details.Currencies.Contains(currency.Alpha, StringComparer.OrdinalIgnoreCase))
        {
            return new PluginStatusReport(
                PluginHealth.Degraded,
                $"The merchant account does not accept {currency.Alpha}, so payments in that currency will fail.");
        }

        if (mode == AuthorizeNetMode.Production && details.IsTestMode)
        {
            return new PluginStatusReport(
                PluginHealth.Degraded,
                "The credentials work, but the merchant account is in test mode, so no real money moves.");
        }

        return new PluginStatusReport(
            PluginHealth.Healthy, $"Authorize.Net accepted the credentials for the {mode} environment.");
    }
}
