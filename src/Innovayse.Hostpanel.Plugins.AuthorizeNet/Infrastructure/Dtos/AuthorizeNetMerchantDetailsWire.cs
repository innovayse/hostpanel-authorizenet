using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Dtos;

/// <summary>The answer to <c>getMerchantDetailsRequest</c>; only the members this plugin reads.</summary>
/// <param name="IsTestMode">Whether the account is in test mode; absent when Authorize.Net did not say.</param>
/// <param name="Currencies">The currencies the account accepts; absent when it names none.</param>
/// <param name="Messages">The messages of the answer.</param>
internal sealed record AuthorizeNetMerchantDetailsWire(
    [property: JsonPropertyName("isTestMode")] bool? IsTestMode,
    [property: JsonPropertyName("currencies")] IReadOnlyList<string>? Currencies,
    [property: JsonPropertyName("messages")] AuthorizeNetMessagesWire? Messages = null)
{
    /// <summary>Maps the answer to the domain type.</summary>
    /// <returns>The merchant details, or <see langword="null"/> when the answer does not say whether the account is in
    /// test mode, which is not an answer to rely on.</returns>
    public AuthorizeNetMerchantDetails? ToDomain()
    {
        return IsTestMode is { } testMode ? new AuthorizeNetMerchantDetails(testMode, Currencies ?? []) : null;
    }
}
