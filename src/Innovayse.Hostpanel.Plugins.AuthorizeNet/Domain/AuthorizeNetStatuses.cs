using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>Reads Authorize.Net's transaction status words and says what each means for a payment.</summary>
internal static class AuthorizeNetStatuses
{
    /// <summary>
    /// Reads a status word such as <c>settledSuccessfully</c> into the enum member named <c>SettledSuccessfully</c>. A word
    /// that is empty, numeric or not a member answers <see cref="AuthorizeNetTransactionStatus.Unknown"/>, so a status
    /// Authorize.Net adds later never throws and never counts as success.
    /// </summary>
    /// <param name="raw">The status word as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns>The member that names the word, or <see cref="AuthorizeNetTransactionStatus.Unknown"/>.</returns>
    public static AuthorizeNetTransactionStatus Parse(string? raw)
    {
        if (string.IsNullOrEmpty(raw) || char.IsDigit(raw[0]))
        {
            return AuthorizeNetTransactionStatus.Unknown;
        }

        return Enum.TryParse(raw, true, out AuthorizeNetTransactionStatus status) && Enum.IsDefined(status)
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
            AuthorizeNetTransactionStatus.RefundSettledSuccessfully or AuthorizeNetTransactionStatus.RefundPendingSettlement
                => AuthorizeNetStatusKind.Refund,
            _ => AuthorizeNetStatusKind.Pending,
        };
    }

    /// <summary>Tells whether a status is the one a refund needs: the payment must have settled.</summary>
    /// <param name="raw">The status word as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for <c>settledSuccessfully</c>.</returns>
    public static bool IsSettled(string? raw)
    {
        return Parse(raw) == AuthorizeNetTransactionStatus.SettledSuccessfully;
    }
}
