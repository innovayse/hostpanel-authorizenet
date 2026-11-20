namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>What <c>getMerchantDetailsRequest</c> says about the merchant account, free of any wire format.</summary>
/// <param name="IsTestMode">Whether the account is in test mode, so transactions move no money.</param>
/// <param name="Currencies">The alphabetic currencies the account accepts, as Authorize.Net wrote them.</param>
internal sealed record AuthorizeNetMerchantDetails(bool IsTestMode, IReadOnlyList<string> Currencies);
