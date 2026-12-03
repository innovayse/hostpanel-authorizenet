namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>How a charge of a stored card ended, as the transaction response says. Values start at 1; 0 is not a
/// kind.</summary>
internal enum AuthorizeNetChargeKind
{
    /// <summary>Authorize.Net approved the charge: the money is taken or on its way.</summary>
    Approved = 1,

    /// <summary>Authorize.Net declined the charge; it is final.</summary>
    Declined = 2,

    /// <summary>The fraud filters hold the charge for review; it is neither taken nor refused yet.</summary>
    Held = 3,
}
