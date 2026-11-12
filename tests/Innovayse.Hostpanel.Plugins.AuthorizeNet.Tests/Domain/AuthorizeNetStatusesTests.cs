using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>Reading Authorize.Net's status words and saying what each means for a payment.</summary>
public sealed class AuthorizeNetStatusesTests
{
    /// <summary>A captured payment is paid; the word is read in any case.</summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("settledSuccessfully")]
    [InlineData("capturedPendingSettlement")]
    [InlineData("SETTLEDSUCCESSFULLY")]
    public void Classify_CalledCapturedStatusesPaid(string word)
    {
        Assert.Equal(AuthorizeNetStatusKind.Paid, AuthorizeNetStatuses.Classify(word));
    }

    /// <summary>Only an explicit refusal, void or lapse is declined.</summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("declined")]
    [InlineData("voided")]
    [InlineData("expired")]
    [InlineData("failedReview")]
    [InlineData("generalError")]
    public void Classify_CallsRefusalsDeclined(string word)
    {
        Assert.Equal(AuthorizeNetStatusKind.Declined, AuthorizeNetStatuses.Classify(word));
    }

    /// <summary>A refund is not the payment.</summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("refundSettledSuccessfully")]
    [InlineData("refundPendingSettlement")]
    public void Classify_CallsRefundsRefunds(string word)
    {
        Assert.Equal(AuthorizeNetStatusKind.Refund, AuthorizeNetStatuses.Classify(word));
    }

    /// <summary>Everything unfinished, held, failed to settle, returned or unknown is pending, never paid and never
    /// declined.</summary>
    /// <param name="word">The status word.</param>
    [Theory]
    [InlineData("authorizedPendingCapture")]
    [InlineData("underReview")]
    [InlineData("approvedReview")]
    [InlineData("FDSPendingReview")]
    [InlineData("FDSAuthorizedPendingReview")]
    [InlineData("settlementError")]
    [InlineData("communicationError")]
    [InlineData("couldNotVoid")]
    [InlineData("returnedItem")]
    [InlineData("chargeback")]
    [InlineData("42")]
    [InlineData("")]
    [InlineData(null)]
    public void Classify_CallsEverythingElsePending(string? word)
    {
        Assert.Equal(AuthorizeNetStatusKind.Pending, AuthorizeNetStatuses.Classify(word));
    }

    /// <summary>Only a settled payment can be refunded.</summary>
    /// <param name="word">The status word.</param>
    /// <param name="settled">Whether the payment counts as settled.</param>
    [Theory]
    [InlineData("settledSuccessfully", true)]
    [InlineData("capturedPendingSettlement", false)]
    [InlineData("declined", false)]
    [InlineData(null, false)]
    public void IsSettled_IsTrueOnlyForASettledPayment(string? word, bool settled)
    {
        Assert.Equal(settled, AuthorizeNetStatuses.IsSettled(word));
    }
}
