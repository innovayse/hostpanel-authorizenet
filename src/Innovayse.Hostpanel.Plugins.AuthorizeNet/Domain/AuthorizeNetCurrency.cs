namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// One currency Authorize.Net can charge in. Authorize.Net takes the value with exactly as many decimals as the minor
/// unit of the currency has, which <c>PluginMoney.GetMinorUnitDigits</c> gives for the numeric code.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Authorize.Net uses, for example <c>USD</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
internal sealed record AuthorizeNetCurrency(string Alpha, string Numeric);
