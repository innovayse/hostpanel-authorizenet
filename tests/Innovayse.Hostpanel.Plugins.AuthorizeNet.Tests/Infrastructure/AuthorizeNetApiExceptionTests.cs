using System.Net;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Infrastructure;

/// <summary>The failure of a call to Authorize.Net: what it carries and what its message may say.</summary>
public sealed class AuthorizeNetApiExceptionTests
{
    /// <summary>The message names the operation, the kind, the HTTP status and the code, in that order.</summary>
    [Fact]
    public void Message_NamesTheOperationTheKindTheStatusAndTheCode()
    {
        var ex = new AuthorizeNetApiException(
            "refund", AuthorizeNetFailureKind.Refused, HttpStatusCode.OK, "54", AuthorizeNetRefusal.NotRefundable);

        Assert.Equal("Authorize.Net refund failed: Refused HTTP 200 54.", ex.Message);
    }

    /// <summary>The message leaves out the status and the code when there are none.</summary>
    [Fact]
    public void Message_WithoutAStatusOrACode_NamesTheKindOnly()
    {
        var ex = new AuthorizeNetApiException("get transaction", AuthorizeNetFailureKind.TimedOut);

        Assert.Equal("Authorize.Net get transaction failed: TimedOut.", ex.Message);
    }

    /// <summary>An empty code is left out like a missing one.</summary>
    [Fact]
    public void Message_WithAnEmptyCode_LeavesTheCodeOut()
    {
        var ex = new AuthorizeNetApiException(
            "void", AuthorizeNetFailureKind.HttpStatus, HttpStatusCode.ServiceUnavailable, string.Empty);

        Assert.Equal("Authorize.Net void failed: HttpStatus HTTP 503.", ex.Message);
    }

    /// <summary>Every member is kept for the caller to decide on, and there is no inner exception whose message could
    /// carry an address.</summary>
    [Fact]
    public void Members_AreKeptAndThereIsNoInnerException()
    {
        var ex = new AuthorizeNetApiException(
            "refund", AuthorizeNetFailureKind.Refused, HttpStatusCode.OK, "54", AuthorizeNetRefusal.NotRefundable);

        Assert.Equal(AuthorizeNetFailureKind.Refused, ex.Kind);
        Assert.Equal(HttpStatusCode.OK, ex.HttpStatus);
        Assert.Equal("54", ex.Code);
        Assert.Equal(AuthorizeNetRefusal.NotRefundable, ex.Refusal);
        Assert.Null(ex.InnerException);
    }

    /// <summary>The optional members default to nothing.</summary>
    [Fact]
    public void Members_DefaultToNothing()
    {
        var ex = new AuthorizeNetApiException("refund", AuthorizeNetFailureKind.Unreachable);

        Assert.Null(ex.HttpStatus);
        Assert.Null(ex.Code);
        Assert.Null(ex.Refusal);
    }
}
