namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// Turns what the host knows about the payer into the billing and customer fields of the hosted payment page. The
/// fields only prefill the page, so a value Authorize.Net would refuse is left out and never fails the payment. A value
/// that would be wrong when cut short, such as a phone number or a customer id, is dropped whole; a name is cut.
/// </summary>
internal static class AuthorizeNetPayers
{
    /// <summary>The longest first or last name Authorize.Net accepts, in characters.</summary>
    private const int MaxNameLength = 50;

    /// <summary>The longest phone number Authorize.Net accepts, in characters.</summary>
    private const int MaxPhoneLength = 25;

    /// <summary>The longest customer id Authorize.Net accepts, in characters.</summary>
    private const int MaxCustomerIdLength = 20;

    /// <summary>The length of an ISO 3166-1 alpha-2 country code.</summary>
    private const int CountryCodeLength = 2;

    /// <summary>Splits the payer's name at its last word.</summary>
    /// <param name="name">The name the host knows, or <see langword="null"/>.</param>
    /// <returns>
    /// The two parts, each cut to the field length, or <see langword="null"/> when the name is missing or blank.
    /// </returns>
    public static AuthorizeNetBillingName? SplitName(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        var cut = trimmed.LastIndexOf(' ');
        return cut < 0
            ? new AuthorizeNetBillingName(null, Cut(trimmed))
            : new AuthorizeNetBillingName(Cut(trimmed[..cut].TrimEnd()), Cut(trimmed[(cut + 1)..]));
    }

    /// <summary>Takes the payer's phone number when it fits the field.</summary>
    /// <param name="phone">The number as the client entered it, or <see langword="null"/>.</param>
    /// <returns>The trimmed number, or <see langword="null"/> when it is missing, blank or too long.</returns>
    public static string? UsablePhone(string? phone)
    {
        var trimmed = phone?.Trim();
        return !string.IsNullOrEmpty(trimmed) && trimmed.Length <= MaxPhoneLength ? trimmed : null;
    }

    /// <summary>Takes the billing country when it is an ISO 3166-1 alpha-2 code.</summary>
    /// <param name="country">The code the host knows, or <see langword="null"/>.</param>
    /// <returns>The code in upper case, or <see langword="null"/> when it is not two letters.</returns>
    public static string? UsableCountry(string? country)
    {
        var trimmed = country?.Trim();
        return trimmed is { Length: CountryCodeLength } && trimmed.All(char.IsAsciiLetter)
            ? trimmed.ToUpperInvariant()
            : null;
    }

    /// <summary>
    /// Takes the host's customer reference as the Authorize.Net customer id when it fits: letters and digits only, at
    /// most twenty characters. A longer one is dropped, never cut, because a cut id could be the id of another
    /// customer.
    /// </summary>
    /// <param name="customerRef">The reference the host keeps for the client, or <see langword="null"/>.</param>
    /// <returns>The id, or <see langword="null"/> when there is none or it does not fit.</returns>
    public static string? UsableCustomerId(string? customerRef)
    {
        var trimmed = customerRef?.Trim();
        return !string.IsNullOrEmpty(trimmed)
            && trimmed.Length <= MaxCustomerIdLength
            && trimmed.All(char.IsAsciiLetterOrDigit)
            ? trimmed
            : null;
    }

    /// <summary>Cuts a name part to the field length.</summary>
    /// <param name="part">The part.</param>
    /// <returns>The part, at most the field length.</returns>
    private static string Cut(string part)
    {
        return AuthorizeNetText.Cut(part, MaxNameLength);
    }
}
