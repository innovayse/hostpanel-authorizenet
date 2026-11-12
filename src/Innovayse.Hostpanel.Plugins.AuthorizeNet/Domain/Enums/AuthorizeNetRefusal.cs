namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>
/// Why Authorize.Net refused a call, as the documented response and error code of the refusal classifies it. The values
/// start at 1; 0 is not valid. New values are only ever appended.
/// </summary>
public enum AuthorizeNetRefusal
{
    /// <summary>The login id or the transaction key is wrong, or the account may not make the call.</summary>
    Credentials = 1,

    /// <summary>The request was malformed or a field was missing or invalid.</summary>
    InvalidRequest = 2,

    /// <summary>The record or the transaction asked for does not exist.</summary>
    NotFound = 3,

    /// <summary>Authorize.Net could not process the request now; the same request may succeed later.</summary>
    Temporary = 4,

    /// <summary>Authorize.Net declined or rejected the transaction.</summary>
    Rejected = 5,

    /// <summary>The transaction cannot be refunded: it is not settled, or the credits would exceed it.</summary>
    NotRefundable = 6,

    /// <summary>The transaction was submitted before.</summary>
    Duplicate = 7,
}
