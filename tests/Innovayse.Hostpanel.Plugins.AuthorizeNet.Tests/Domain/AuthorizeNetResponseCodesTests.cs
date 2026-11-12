using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The table of documented response codes: a code means what it says, no other is classified.</summary>
public sealed class AuthorizeNetResponseCodesTests
{
    /// <summary>A documented code is classified as the table says.</summary>
    /// <param name="code">The code.</param>
    /// <param name="expected">The meaning the table gives it.</param>
    [Theory]
    [InlineData("E00007", AuthorizeNetRefusal.Credentials)]
    [InlineData("E00001", AuthorizeNetRefusal.Temporary)]
    [InlineData("E00040", AuthorizeNetRefusal.NotFound)]
    [InlineData("E00013", AuthorizeNetRefusal.InvalidRequest)]
    [InlineData("E00027", AuthorizeNetRefusal.Rejected)]
    [InlineData("11", AuthorizeNetRefusal.Duplicate)]
    [InlineData("50", AuthorizeNetRefusal.NotRefundable)]
    [InlineData("54", AuthorizeNetRefusal.NotRefundable)]
    public void TryClassify_ClassifiesADocumentedCode(string code, AuthorizeNetRefusal expected)
    {
        Assert.True(AuthorizeNetResponseCodes.TryClassify(code, out var refusal));
        Assert.Equal(expected, refusal);
    }

    /// <summary>A code that is not documented, successful, empty or not a code at all is never classified.</summary>
    /// <param name="code">The code.</param>
    [Theory]
    [InlineData("I00001")]
    [InlineData("E99999")]
    [InlineData("e00007")]
    [InlineData("999")]
    [InlineData("see the account")]
    [InlineData("")]
    [InlineData(null)]
    public void TryClassify_DoesNotClassifyAnUnknownCode(string? code)
    {
        Assert.False(AuthorizeNetResponseCodes.TryClassify(code, out _));
    }
}
