using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;

/// <summary>The Authorize.Net API address of each environment. The two are separate systems with separate
/// credentials.</summary>
internal static class AuthorizeNetEndpoints
{
    /// <summary>The sandbox API address; one address takes every JSON request.</summary>
    private const string SandboxApi = "https://apitest.authorize.net/xml/v1/request.api";

    /// <summary>The production API address; one address takes every JSON request.</summary>
    private const string ProductionApi = "https://api.authorize.net/xml/v1/request.api";

    /// <summary>Gets the API address of a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The address.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined mode.</exception>
    public static Uri ApiFor(AuthorizeNetMode mode)
    {
        return new Uri(mode switch
        {
            AuthorizeNetMode.Sandbox => SandboxApi,
            AuthorizeNetMode.Production => ProductionApi,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown Authorize.Net mode."),
        });
    }
}
