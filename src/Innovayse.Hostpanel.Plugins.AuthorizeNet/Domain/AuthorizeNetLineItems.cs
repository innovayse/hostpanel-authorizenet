using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// Turns the invoice lines of the host into the line items of the hosted payment page. The list is sent whole or not at
/// all: a cut list would show the payer lines that do not add up to the amount charged.
/// </summary>
internal static class AuthorizeNetLineItems
{
    /// <summary>The most line items Authorize.Net accepts.</summary>
    private const int MaxLines = 30;

    /// <summary>The longest item name Authorize.Net accepts, in characters.</summary>
    private const int MaxNameLength = 31;

    /// <summary>The longest item description Authorize.Net accepts, in characters.</summary>
    private const int MaxDescriptionLength = 255;

    /// <summary>The most decimals Authorize.Net takes in a quantity.</summary>
    private const int QuantityDecimals = 4;

    /// <summary>Builds the line items of a payment.</summary>
    /// <param name="lines">The lines the host sent, or <see langword="null"/>.</param>
    /// <param name="amountMinor">The amount charged, in minor units.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <returns>
    /// The line items, or <see langword="null"/> when there are none, there are more than thirty, a line cannot be
    /// written the way Authorize.Net takes it, or the lines do not add up to the amount exactly.
    /// </returns>
    public static IReadOnlyList<AuthorizeNetLineItem>? From(
        IReadOnlyList<PaymentInvoiceLine>? lines, long amountMinor, AuthorizeNetCurrency currency)
    {
        if (lines is null || lines.Count == 0 || lines.Count > MaxLines)
        {
            return null;
        }

        var items = new List<AuthorizeNetLineItem>(lines.Count);
        decimal total = 0;
        foreach (var line in lines)
        {
            var description = line.Description?.Trim();
            if (string.IsNullOrEmpty(description)
                || line.Quantity <= 0
                || line.UnitAmountMinor <= 0
                || decimal.Round(line.Quantity, QuantityDecimals) != line.Quantity)
            {
                return null;
            }

            total += line.Quantity * line.UnitAmountMinor;
            items.Add(new AuthorizeNetLineItem(
                (items.Count + 1).ToString(CultureInfo.InvariantCulture),
                AuthorizeNetText.Cut(description, MaxNameLength),
                AuthorizeNetText.Cut(description, MaxDescriptionLength),
                line.Quantity.ToString(CultureInfo.InvariantCulture),
                AuthorizeNetCurrencies.ToValueText(line.UnitAmountMinor, currency)));
        }

        return total == amountMinor ? items : null;
    }
}
