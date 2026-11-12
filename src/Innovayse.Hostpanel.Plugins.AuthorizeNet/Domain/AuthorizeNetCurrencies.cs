using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>The currencies Authorize.Net charges in and the conversion between the host's minor units and its decimal
/// text.</summary>
internal static class AuthorizeNetCurrencies
{
    /// <summary>Every currency the Authorize.Net API documents for a transaction.</summary>
    private static readonly AuthorizeNetCurrency[] Supported =
    [
        new("AUD", "036", 2),
        new("CAD", "124", 2),
        new("DKK", "208", 2),
        new("EUR", "978", 2),
        new("GBP", "826", 2),
        new("NOK", "578", 2),
        new("NZD", "554", 2),
        new("PLN", "985", 2),
        new("SEK", "752", 2),
        new("USD", "840", 2),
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

        var major = amountMinor / Pow10(currency.MinorExponent);
        var format = "F" + currency.MinorExponent.ToString(CultureInfo.InvariantCulture);
        return major.ToString(format, CultureInfo.InvariantCulture);
    }

    /// <summary>Reads Authorize.Net's decimal text back into minor units, exactly.</summary>
    /// <param name="value">The value as Authorize.Net wrote it; may be <see langword="null"/>.</param>
    /// <param name="currency">The currency the value is in.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when the text is missing, is anything but digits with an
    /// optional
    /// decimal point (no sign, no spaces, no thousands separators, no exponent), is zero, does not fit a <see
    /// langword="long"/>
    /// in minor units, or has more decimals than the currency has. It is never rounded: a rounded amount could make a
    /// payment
    /// look like the invoice amount.
    /// </returns>
    public static long? ToMinor(string? value, AuthorizeNetCurrency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var major))
        {
            return null;
        }

        // The limit is checked before the multiplication, so a huge value is refused instead of overflowing.
        var factor = Pow10(currency.MinorExponent);
        if (major <= 0 || major > long.MaxValue / factor)
        {
            return null;
        }

        var minor = major * factor;
        return minor == decimal.Truncate(minor) ? (long)minor : null;
    }

    /// <summary>Gets ten to the power of a small non-negative exponent as an exact decimal.</summary>
    /// <param name="exponent">The exponent.</param>
    /// <returns>The power.</returns>
    private static decimal Pow10(int exponent)
    {
        var result = 1m;
        for (var i = 0; i < exponent; i++)
        {
            result *= 10m;
        }

        return result;
    }
}
