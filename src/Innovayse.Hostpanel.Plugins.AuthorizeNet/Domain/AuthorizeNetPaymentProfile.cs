namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>A card kept in a customer profile at Authorize.Net, as <c>getCustomerProfileRequest</c> reports it. The
/// card number and the expiration date are masked by Authorize.Net, so only the last four digits are known.</summary>
/// <param name="PaymentProfileId">The id Authorize.Net assigned to the payment profile.</param>
/// <param name="CardLastFour">The last four digits of the card, or <see langword="null"/> when the profile holds no
/// card.</param>
/// <param name="CardType">The card brand as Authorize.Net names it, or <see langword="null"/> when it names
/// none.</param>
/// <param name="IsDefault">Whether Authorize.Net marks this profile as the customer's default.</param>
internal sealed record AuthorizeNetPaymentProfile(
    string PaymentProfileId, string? CardLastFour, string? CardType, bool IsDefault);
