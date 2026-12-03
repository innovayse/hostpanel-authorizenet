using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>Reads Authorize.Net's transaction status words and says what each means for a payment.</summary>
internal static class AuthorizeNetStatuses
{
    /// <summary>
    /// The status words Authorize.Net documents for a transaction, each with the member that names it. Only a word in
    /// this table is understood; the words are matched without regard to case.
    /// </summary>
    private static readonly Dictionary<string, AuthorizeNetTransactionStatus> Words =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["authorizedPendingCapture"] = AuthorizeNetTransactionStatus.AuthorizedPendingCapture,
            ["capturedPendingSettlement"] = AuthorizeNetTransactionStatus.CapturedPendingSettlement,
            ["communicationError"] = AuthorizeNetTransactionStatus.CommunicationError,
            ["refundSettledSuccessfully"] = AuthorizeNetTransactionStatus.RefundSettledSuccessfully,
            ["refundPendingSettlement"] = AuthorizeNetTransactionStatus.RefundPendingSettlement,
            ["approvedReview"] = AuthorizeNetTransactionStatus.ApprovedReview,
            ["declined"] = AuthorizeNetTransactionStatus.Declined,
            ["couldNotVoid"] = AuthorizeNetTransactionStatus.CouldNotVoid,
            ["expired"] = AuthorizeNetTransactionStatus.Expired,
            ["generalError"] = AuthorizeNetTransactionStatus.GeneralError,
            ["failedReview"] = AuthorizeNetTransactionStatus.FailedReview,
            ["settledSuccessfully"] = AuthorizeNetTransactionStatus.SettledSuccessfully,
            ["settlementError"] = AuthorizeNetTransactionStatus.SettlementError,
            ["underReview"] = AuthorizeNetTransactionStatus.UnderReview,
            ["voided"] = AuthorizeNetTransactionStatus.Voided,
            ["FDSPendingReview"] = AuthorizeNetTransactionStatus.FdsPendingReview,
            ["FDSAuthorizedPendingReview"] = AuthorizeNetTransactionStatus.FdsAuthorizedPendingReview,
            ["returnedItem"] = AuthorizeNetTransactionStatus.ReturnedItem,
        };

    /// <summary>
    /// Reads a status word such as <c>settledSuccessfully</c> into the member that names it, through the table of
    /// documented words. A word that is empty, numeric or not in the table answers
    /// <see cref="AuthorizeNetTransactionStatus.Unknown"/>, so a status
    /// Authorize.Net adds later never throws and never counts as success.
    /// </summary>
    /// <param name="raw">The status word as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns>The member that names the word, or <see cref="AuthorizeNetTransactionStatus.Unknown"/>.</returns>
    public static AuthorizeNetTransactionStatus Parse(string? raw)
    {
        return raw is not null && Words.TryGetValue(raw, out var status)
            ? status
            : AuthorizeNetTransactionStatus.Unknown;
    }

    /// <summary>
    /// Says what a status means for the payment. Only a captured payment is paid, and only an explicit refusal, void or
    /// lapse is declined; everything else (a review, a held payment, a failed settlement, a status this plugin does not
    /// know) is pending, which credits nothing and is asked about again.
    /// </summary>
    /// <param name="raw">The status word as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns>The kind of the status.</returns>
    public static AuthorizeNetStatusKind Classify(string? raw)
    {
        return Parse(raw) switch
        {
            AuthorizeNetTransactionStatus.SettledSuccessfully or AuthorizeNetTransactionStatus.CapturedPendingSettlement
                => AuthorizeNetStatusKind.Paid,
            AuthorizeNetTransactionStatus.Declined
                or AuthorizeNetTransactionStatus.Voided
                or AuthorizeNetTransactionStatus.Expired
                or AuthorizeNetTransactionStatus.FailedReview
                or AuthorizeNetTransactionStatus.GeneralError
                => AuthorizeNetStatusKind.Declined,
            AuthorizeNetTransactionStatus.RefundSettledSuccessfully
                or AuthorizeNetTransactionStatus.RefundPendingSettlement
                => AuthorizeNetStatusKind.Refund,
            _ => AuthorizeNetStatusKind.Pending,
        };
    }

    /// <summary>
    /// Tells whether a status word says that a payment which was captured has been taken back since: voided, returned
    /// or failed at settlement. It is read only for a payment the plugin has already seen paid, because only then is it
    /// a reversal; for any other payment the same words mean it never took the money.
    /// </summary>
    /// <param name="raw">The status word as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the word is one of the three reversal words.</returns>
    public static bool IsReversal(string? raw)
    {
        return Parse(raw) is AuthorizeNetTransactionStatus.Voided
            or AuthorizeNetTransactionStatus.ReturnedItem
            or AuthorizeNetTransactionStatus.SettlementError;
    }
}
