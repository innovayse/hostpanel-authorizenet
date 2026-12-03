using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>One payment profile of a customer profile, with its card masked by Authorize.Net.</summary>
/// <param name="CustomerPaymentProfileId">The id of the payment profile.</param>
/// <param name="DefaultPaymentProfile">Whether the profile is the customer's default.</param>
/// <param name="Payment">The payment method; its card is masked.</param>
internal sealed record AuthorizeNetPaymentProfileWire(
    [property: JsonPropertyName("customerPaymentProfileId"),
        JsonConverter(typeof(AuthorizeNetScalarTextConverter))] string? CustomerPaymentProfileId,
    [property: JsonPropertyName("defaultPaymentProfile")] bool? DefaultPaymentProfile = null,
    [property: JsonPropertyName("payment")] AuthorizeNetPaymentWire? Payment = null)
{
    /// <summary>The number of digits of a card number the plugin keeps.</summary>
    private const int CardDigits = 4;

    /// <summary>Converts the wire profile into the plugin's own payment profile.</summary>
    /// <returns>The profile, or <see langword="null"/> when it has no usable id.</returns>
    public AuthorizeNetPaymentProfile? ToDomain()
    {
        if (CustomerPaymentProfileId is not { } profileId || !AuthorizeNetReferences.IsValidProfileId(profileId))
        {
            return null;
        }

        var card = Payment?.CreditCard;
        var number = card?.CardNumber;
        var lastFour = number is { Length: >= CardDigits } && number[^CardDigits..].All(char.IsAsciiDigit)
            ? number[^CardDigits..]
            : null;
        return new AuthorizeNetPaymentProfile(
            profileId, lastFour, card?.CardType, DefaultPaymentProfile == true);
    }
}
