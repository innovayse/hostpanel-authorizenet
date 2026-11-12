namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>
/// The status of a transaction as Authorize.Net reports it (<c>settledSuccessfully</c>, <c>declined</c> and so on).
/// Read
/// with <see cref="AuthorizeNetStatuses.Parse"/>. Values start at 1.
/// </summary>
internal enum AuthorizeNetTransactionStatus
{
    /// <summary>A status this plugin does not know; treated as not finished.</summary>
    Unknown = 1,

    /// <summary>The card was authorized and not yet captured; no money has moved.</summary>
    AuthorizedPendingCapture = 2,

    /// <summary>The payment was captured and waits for the next settlement.</summary>
    CapturedPendingSettlement = 3,

    /// <summary>The processor could not be reached; the outcome is not known.</summary>
    CommunicationError = 4,

    /// <summary>A refund that has settled.</summary>
    RefundSettledSuccessfully = 5,

    /// <summary>A refund that waits for the next settlement.</summary>
    RefundPendingSettlement = 6,

    /// <summary>The payment was approved after a review.</summary>
    ApprovedReview = 7,

    /// <summary>The payment was declined.</summary>
    Declined = 8,

    /// <summary>A void was tried and could not be done; the transaction still stands.</summary>
    CouldNotVoid = 9,

    /// <summary>The authorization lapsed before it was captured.</summary>
    Expired = 10,

    /// <summary>The transaction failed with a general error.</summary>
    GeneralError = 11,

    /// <summary>The payment failed its review.</summary>
    FailedReview = 12,

    /// <summary>The payment settled; the money reached the merchant account.</summary>
    SettledSuccessfully = 13,

    /// <summary>The payment was captured and the settlement failed.</summary>
    SettlementError = 14,

    /// <summary>The payment is under review.</summary>
    UnderReview = 15,

    /// <summary>The payment was voided before it settled.</summary>
    Voided = 16,

    /// <summary>The fraud filters hold the payment for review.</summary>
    FdsPendingReview = 17,

    /// <summary>The fraud filters hold an authorized payment for review.</summary>
    FdsAuthorizedPendingReview = 18,

    /// <summary>A bank payment that was returned.</summary>
    ReturnedItem = 19,
}
