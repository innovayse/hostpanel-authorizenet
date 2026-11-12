namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>One currency Authorize.Net can charge in.</summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Authorize.Net uses, for example <c>USD</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>840</c>.</param>
/// <param name="MinorExponent">
/// How many decimals the currency has (ISO 4217). The host's <c>amountMinor</c> is the value times ten to this power,
/// and
/// Authorize.Net takes the value with exactly this many decimals.
/// </param>
internal sealed record AuthorizeNetCurrency(string Alpha, string Numeric, int MinorExponent);
