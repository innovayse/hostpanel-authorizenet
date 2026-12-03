using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The payment reference, the transaction id and the reference of a refund.</summary>
public sealed class AuthorizeNetReferencesTests
{
    /// <summary>A reference is one to twenty letters, digits, dots, hyphens or underscores.</summary>
    /// <param name="reference">The text.</param>
    /// <param name="valid">Whether it must be accepted.</param>
    [Theory]
    [InlineData("INV12-1731398400", true)]
    [InlineData("a", true)]
    [InlineData("A.b_c-9", true)]
    [InlineData("12345678901234567890", true)]
    [InlineData("123456789012345678901", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("a b", false)]
    [InlineData("a:b", false)]
    [InlineData("a/b", false)]
    [InlineData("é", false)]
    public void IsValidReference_AcceptsOnlyTheShapeTheStoreAndTheInvoiceNumberTake(string? reference, bool valid)
    {
        Assert.Equal(valid, AuthorizeNetReferences.IsValidReference(reference));
    }

    /// <summary>A transaction id is digits only, not all zero, and not longer than twenty.</summary>
    /// <param name="transactionId">The text.</param>
    /// <param name="valid">Whether it must be accepted.</param>
    [Theory]
    [InlineData("2149186960", true)]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("000", false)]
    [InlineData("12a", false)]
    [InlineData("-5", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("123456789012345678901", false)]
    public void IsValidTransactionId_AcceptsOnlyAssignedIds(string? transactionId, bool valid)
    {
        Assert.Equal(valid, AuthorizeNetReferences.IsValidTransactionId(transactionId));
    }

    /// <summary>The refund reference fits an invoice number and is a valid reference itself.</summary>
    [Fact]
    public void ForRefund_FillsAnInvoiceNumberAndIsAValidReference()
    {
        var reference = AuthorizeNetReferences.ForRefund("refund-1");

        Assert.Equal(AuthorizeNetReferences.MaxReferenceLength, reference.Length);
        Assert.StartsWith("R", reference, StringComparison.Ordinal);
        Assert.True(AuthorizeNetReferences.IsValidReference(reference));
        Assert.Matches("^R[0-9a-f]{19}$", reference);
    }

    /// <summary>The same refund id always gives the same reference, and another id gives another.</summary>
    [Fact]
    public void ForRefund_IsStablePerRefundId()
    {
        Assert.Equal(AuthorizeNetReferences.ForRefund("refund-1"), AuthorizeNetReferences.ForRefund("refund-1"));
        Assert.NotEqual(AuthorizeNetReferences.ForRefund("refund-1"), AuthorizeNetReferences.ForRefund("refund-2"));
    }

    /// <summary>Two long ids that differ only at the end are two refunds: the id is digested whole, never
    /// cut.</summary>
    [Fact]
    public void ForRefund_DigestsTheWholeId()
    {
        var shared = new string('a', 60);

        Assert.NotEqual(AuthorizeNetReferences.ForRefund(shared + "1111"),
            AuthorizeNetReferences.ForRefund(shared + "2222"));
    }

    /// <summary>A blank refund id would match every refund, so it is refused.</summary>
    /// <param name="refundId">The id.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ForRefund_RefusesABlankId(string refundId)
    {
        Assert.Throws<ArgumentException>(() => AuthorizeNetReferences.ForRefund(refundId));
    }

    /// <summary>A charge reference is at most twenty characters, starts with its own prefix, and is the same for the
    /// same key.</summary>
    [Fact]
    public void ForCharge_IsStableDistinctAndShortEnough()
    {
        var reference = AuthorizeNetReferences.ForCharge("attempt-1");

        Assert.Equal(reference, AuthorizeNetReferences.ForCharge("attempt-1"));
        Assert.NotEqual(reference, AuthorizeNetReferences.ForCharge("attempt-2"));
        Assert.NotEqual(AuthorizeNetReferences.ForRefund("attempt-1"), reference);
        Assert.Equal(AuthorizeNetReferences.MaxReferenceLength, reference.Length);
        Assert.StartsWith("C", reference, StringComparison.Ordinal);
    }

    /// <summary>A client reference that fits the customer id is used as it is, and a longer one is digested, never
    /// cut.</summary>
    [Fact]
    public void ForCustomer_KeepsAFittingReferenceAndDigestsALongOne()
    {
        var shared = new string('a', 30);

        Assert.Equal("client42", AuthorizeNetReferences.ForCustomer("client42"));
        Assert.NotEqual(
            AuthorizeNetReferences.ForCustomer(shared + "1"), AuthorizeNetReferences.ForCustomer(shared + "2"));
        Assert.Equal(AuthorizeNetReferences.MaxReferenceLength, AuthorizeNetReferences.ForCustomer(shared).Length);
    }

    /// <summary>Only digits that are not all zero are a profile id.</summary>
    /// <param name="id">The text.</param>
    /// <param name="expected">Whether it is a profile id.</param>
    [Theory]
    [InlineData("900100", true)]
    [InlineData("0", false)]
    [InlineData("12a", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidProfileId_AcceptsOnlyAssignedLookingIds(string? id, bool expected)
    {
        Assert.Equal(expected, AuthorizeNetReferences.IsValidProfileId(id));
    }
}
