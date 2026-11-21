using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>The currencies Authorize.Net charges in and the conversion between the host's minor units and its decimal
/// text.</summary>
internal static class AuthorizeNetCurrencies
{
    /// <summary>Every currency the Authorize.Net API documents for a transaction.</summary>
    private static readonly AuthorizeNetCurrency[] Supported =
    [
        new("AUD", "036"),
        new("CAD", "124"),
        new("DKK", "208"),
        new("EUR", "978"),
        new("GBP", "826"),
        new("NOK", "578"),
        new("NZD", "554"),
        new("PLN", "985"),
        new("SEK", "752"),
        new("USD", "840"),
    ];

    /// <summary>Finds a currency by its alphabetic code.</summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when Authorize.Net does not charge in it.</returns>
    public static AuthorizeNetCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Writes an amount in minor units as the decimal text Authorize.Net expects.</summary>
    /// <param name="amountMinor">The amount in the host's minor units; positive.</param>
    /// <param name="currency">The currency the amount is in.</param>
    /// <returns>The value with a dot and exactly the decimals of the currency, for example <c>10.50</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static string ToValueText(long amountMinor, AuthorizeNetCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "An amount must be positive.");
        }

        return PluginMoney.ToDecimalText(amountMinor, currency.Numeric);
    }

    /// <summary>Reads Authorize.Net's decimal text back into minor units, exactly.</summary>
    /// <param name="value">The value as Authorize.Net wrote it; may be <see langword="null"/>.</param>
    /// <param name="currency">The currency the value is in.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when the text is missing, is anything but digits with an
    /// optional decimal point (no sign, no spaces, no thousands separators, no exponent), is zero, does not fit a
    /// <see langword="long"/> in minor units, or has more decimals than the currency has. It is never rounded: a
    /// rounded amount could make a payment look like the invoice amount.
    /// </returns>
    public static long? ToMinor(string? value, AuthorizeNetCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (value is null)
        {
            return null;
        }

        try
        {
            var minor = PluginMoney.ToMinorUnits(value, currency.Numeric);
            return minor > 0 ? minor : null;
        }
        catch (FormatException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }
}
