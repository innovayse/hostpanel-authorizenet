namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>
/// What an Authorize.Net webhook delivery announces, as far as this plugin acts on it. Every event the plugin does not
/// know reads as <see cref="Other"/>, so a new event is acknowledged and ignored. Values start at 1; 0 is not a kind.
/// </summary>
internal enum AuthorizeNetWebhookEventKind
{
    /// <summary>An event this plugin does not act on.</summary>
    Other = 1,

    /// <summary>A payment event: the transaction the delivery names probably changed and is worth reading.</summary>
    Payment = 2,
}
