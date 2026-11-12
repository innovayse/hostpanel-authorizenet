using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>What the transactions found under one payment reference say about the payment.</summary>
public sealed class AuthorizeNetMatchesTests
{
    /// <summary>The payment reference every case looks for.</summary>
    private const string Reference = "INV1-1";

    /// <summary>Builds a list line.</summary>
    /// <param name="id">The transaction id.</param>
    /// <param name="status">The status word.</param>
    /// <param name="invoice">The invoice number.</param>
    /// <returns>The summary.</returns>
    private static AuthorizeNetTransactionSummary Line(string? id, string status, string? invoice = Reference)
    {
        return new AuthorizeNetTransactionSummary(id, invoice, status);
    }

    /// <summary>A payer who has not paid leaves no transaction: pending, not declined.</summary>
    [Fact]
    public void Choose_IsPendingWhenNothingWasFound()
    {
        var match = AuthorizeNetMatches.Choose([], Reference);

        Assert.Equal(AuthorizeNetStatusKind.Pending, match.Kind);
        Assert.Null(match.TransactionId);
        Assert.Null(match.RawStatus);
    }

    /// <summary>One captured transaction is the payment, whatever refused attempts came before it.</summary>
    [Fact]
    public void Choose_IsPaidWithTheOneCapturedTransaction()
    {
        var match = AuthorizeNetMatches.Choose(
            [Line("11", "declined"), Line("12", "settledSuccessfully"), Line("13", "declined")],
            Reference);

        Assert.Equal(AuthorizeNetStatusKind.Paid, match.Kind);
        Assert.Equal("12", match.TransactionId);
        Assert.Equal("settledSuccessfully", match.RawStatus);
    }

    /// <summary>The same captured transaction in two lists is one transaction.</summary>
    [Fact]
    public void Choose_CountsTheSameTransactionOnce()
    {
        var match = AuthorizeNetMatches.Choose(
            [Line("12", "capturedPendingSettlement"), Line("12", "settledSuccessfully")], Reference);

        Assert.Equal(AuthorizeNetStatusKind.Paid, match.Kind);
        Assert.Equal("12", match.TransactionId);
    }

    /// <summary>Two different captured transactions under one reference cannot be told apart, so they are
    /// raised.</summary>
    [Fact]
    public void Choose_RaisesTwoCapturedTransactions()
    {
        Assert.Throws<InvalidOperationException>(
            () => AuthorizeNetMatches.Choose([Line("12", "settledSuccessfully"), Line("13", "settledSuccessfully")],
                Reference));
    }

    /// <summary>A captured transaction without a usable id is raised, not skipped.</summary>
    /// <param name="id">The unusable id.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("abc")]
    public void Choose_RaisesACapturedTransactionWithoutAUsableId(string? id)
    {
        Assert.Throws<InvalidOperationException>(
            () => AuthorizeNetMatches.Choose([Line(id, "settledSuccessfully")], Reference));
    }

    /// <summary>When every attempt was refused the payment is declined.</summary>
    [Fact]
    public void Choose_IsDeclinedWhenEveryAttemptWasRefused()
    {
        var match = AuthorizeNetMatches.Choose([Line("11", "declined"), Line("12", "voided")], Reference);

        Assert.Equal(AuthorizeNetStatusKind.Declined, match.Kind);
        Assert.Equal("voided", match.RawStatus);
    }

    /// <summary>An attempt still under review keeps the payment pending, even beside a refused one.</summary>
    [Fact]
    public void Choose_IsPendingWhileAnAttemptIsOpen()
    {
        var match = AuthorizeNetMatches.Choose([Line("11", "declined"), Line("12", "FDSPendingReview")], Reference);

        Assert.Equal(AuthorizeNetStatusKind.Pending, match.Kind);
        Assert.Equal("FDSPendingReview", match.RawStatus);
    }

    /// <summary>Refunds and transactions of another invoice number are not the payment.</summary>
    [Fact]
    public void Choose_IgnoresRefundsAndOtherInvoiceNumbers()
    {
        var match = AuthorizeNetMatches.Choose(
            [Line("21", "refundSettledSuccessfully"), Line("22", "settledSuccessfully", "INV9-9"),
                Line("23", "settledSuccessfully", null)],
            Reference);

        Assert.Equal(AuthorizeNetStatusKind.Pending, match.Kind);
        Assert.Null(match.RawStatus);
    }

    /// <summary>A blank reference asks about nothing and is refused.</summary>
    [Fact]
    public void Choose_RefusesABlankReference()
    {
        Assert.Throws<ArgumentException>(() => AuthorizeNetMatches.Choose([], " "));
    }
}
