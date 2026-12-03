using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>A transaction as <c>getTransactionDetailsRequest</c> returns it.</summary>
/// <param name="TransId">The transaction id Authorize.Net assigned.</param>
/// <param name="TransactionStatus">The status word, for example <c>settledSuccessfully</c>.</param>
/// <param name="Order">The order block, which holds the invoice number.</param>
/// <param name="SettleAmount">The settled amount, written as text or as a number.</param>
/// <param name="AuthAmount">The authorized amount, written as text or as a number.</param>
/// <param name="Payment">The payment method.</param>
/// <param name="Profile">The customer and payment profile the transaction used, when it used any.</param>
internal sealed record AuthorizeNetTransactionWire(
    [property: JsonPropertyName("transId"), JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? TransId,
    [property: JsonPropertyName("transactionStatus")] string? TransactionStatus,
    [property: JsonPropertyName("order")] AuthorizeNetOrderWire? Order = null,
    [property: JsonPropertyName("settleAmount"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? SettleAmount = null,
    [property: JsonPropertyName("authAmount"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? AuthAmount = null,
    [property: JsonPropertyName("payment")] AuthorizeNetPaymentWire? Payment = null,
    [property: JsonPropertyName("profile")] AuthorizeNetProfileWire? Profile = null)
{
    /// <summary>The number of digits of a card number the plugin keeps.</summary>
    private const int CardDigits = 4;

    /// <summary>Converts the wire transaction into the plugin's own transaction.</summary>
    /// <returns>The transaction; its amount is the settled amount, else the authorized one.</returns>
    public AuthorizeNetTransaction ToDomain()
    {
        return new AuthorizeNetTransaction(
            TransId,
            Order?.InvoiceNumber,
            TransactionStatus,
            SettleAmount ?? AuthAmount,
            LastFour(Payment?.CreditCard?.CardNumber),
            Profile?.CustomerProfileId,
            Profile?.CustomerPaymentProfileId);
    }

    /// <summary>Takes the last four digits of a masked card number.</summary>
    /// <param name="cardNumber">The masked card number, for example <c>XXXX1111</c>; may be <see
    /// langword="null"/>.</param>
    /// <returns>The four digits, or <see langword="null"/> when the number does not end in four digits.</returns>
    private static string? LastFour(string? cardNumber)
    {
        if (cardNumber is null || cardNumber.Length < CardDigits)
        {
            return null;
        }

        var tail = cardNumber[^CardDigits..];
        return tail.All(char.IsAsciiDigit) ? tail : null;
    }
}
