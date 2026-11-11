namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>
/// Which Authorize.Net environment the plugin talks to, the <c>mode</c> setting. The sandbox and the production
/// environment are two separate systems with their own hosts and their own credentials, so the mode decides the API
/// address, the payment page address and which credentials are read. Values start at 1; 0 is not a mode.
/// </summary>
internal enum AuthorizeNetMode
{
    /// <summary>The sandbox: payments are simulated and no real money moves.</summary>
    Sandbox = 1,

    /// <summary>The production environment: payments are real and money moves.</summary>
    Production = 2,
}
