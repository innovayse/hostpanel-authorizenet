namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>What a transaction status means for the payment it belongs to. Values start at 1; 0 is not a
/// kind.</summary>
internal enum AuthorizeNetStatusKind
{
    /// <summary>Not finished, held for review, not understood or not good enough to credit: nothing is
    /// credited.</summary>
    Pending = 1,

    /// <summary>The payment was captured: the money is taken or on its way.</summary>
    Paid = 2,

    /// <summary>The payment was refused, voided or lapsed: no money was taken.</summary>
    Declined = 3,

    /// <summary>The transaction is a refund, not the payment itself.</summary>
    Refund = 4,
}
