using System.Net;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Infrastructure;

/// <summary>The API client: how it reads answers, what a failure reveals, and how it reads the transaction
/// lists.</summary>
public sealed class AuthorizeNetApiClientTests
{
    /// <summary>The login id of the client under test; tests assert it never leaks.</summary>
    private const string LoginId = "login-synthetic";

    /// <summary>Builds a client wired to a fake Authorize.Net.</summary>
    /// <param name="handler">The fake Authorize.Net.</param>
    /// <returns>The client.</returns>
    private static AuthorizeNetApiClient ClientFor(FakeHttpMessageHandler handler)
    {
        return new AuthorizeNetApiClient(
            new HttpClient(handler),
            AuthorizeNetMode.Sandbox,
            new AuthorizeNetCredentials(LoginId, "key-synthetic"),
            new FixedTimeProvider(),
            NullLogger.Instance);
    }

    /// <summary>Builds a page of list lines that belong to other payments.</summary>
    /// <param name="count">How many lines.</param>
    /// <returns>The lines, written as JSON.</returns>
    private static string[] OtherLines(int count)
    {
        return Enumerable.Range(1, count).Select(
            i => AuthorizeNetSamples.Line("settledSuccessfully", "OTHER-" + i, (1000 + i).ToString())).ToArray();
    }

    /// <summary>An answer that starts with the byte order mark is read like any other.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_ReadsAnAnswerWithAByteOrderMark()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("settledSuccessfully"), byteOrderMark: true);

        var transaction = await ClientFor(handler).GetTransactionAsync(AuthorizeNetSamples.TransactionId,
            CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.TransactionId, transaction.TransactionId);
        Assert.Equal("1111", transaction.CardLastFour);
        Assert.Equal("10.50", transaction.Amount);
    }

    /// <summary>A status other than 200 is a failure that reports the status and none of the body.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_RaisesAFailureStatusWithoutTheBody()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, "<html>" + AuthorizeNetSamples.Detail + "</html>",
            HttpStatusCode.ServiceUnavailable);

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).GetTransactionAsync(AuthorizeNetSamples.TransactionId, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.HttpStatus, ex.Kind);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.HttpStatus);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(LoginId, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A body that is not the JSON the call promises is an unusable answer.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_RaisesAnAnswerThatIsNotJson()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.TransactionDetailsRequest, "not json " + AuthorizeNetSamples.Detail);

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).GetTransactionAsync(AuthorizeNetSamples.TransactionId, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.UnusableAnswer, ex.Kind);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>A broken connection is a failure without a status, and its own text is not repeated.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_RaisesABrokenConnectionWithoutAStatus()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(AuthorizeNetRequests.TransactionDetailsRequest,
            new HttpRequestException(AuthorizeNetSamples.Detail));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).GetTransactionAsync(AuthorizeNetSamples.TransactionId, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.Unreachable, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.Null(ex.HttpStatus);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A cancellation the caller asked for stays a cancellation and is not turned into a failure of
    /// Authorize.Net.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetTransactionAsync_KeepsACancellationTheCallerAskedFor()
    {
        var handler = new FakeHttpMessageHandler();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ClientFor(handler).GetTransactionAsync(AuthorizeNetSamples.TransactionId, cancelled.Token));
    }

    /// <summary>A list longer than one page is read page by page, counting from page one, until its whole total is
    /// read.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_ReadsEveryPageOfALongList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1001, OtherLines(AuthorizeNetRequests.PageSize)));
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1001, AuthorizeNetSamples.Line("settledSuccessfully")));
        handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        var found = await ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference,
            CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.TransactionId, Assert.Single(found).TransactionId);
        var pages = new List<int>();
        foreach (var request in handler.Requests.Where(r => r.Root == AuthorizeNetRequests.UnsettledListRequest))
        {
            using var content = request.Content();
            pages.Add(content.RootElement.GetProperty("paging").GetProperty("offset").GetInt32());
        }

        Assert.Equal(new[] { 1, 2 }, pages);
    }

    /// <summary>A list that stays longer than the client reads is raised, never read as if the payment were not in
    /// it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_RaisesAListItWillNotReadToTheEnd()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1_000_000, OtherLines(AuthorizeNetRequests.PageSize)));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.ListTooLong, ex.Kind);
    }

    /// <summary>A full page without a total cannot be told from a cut list, so it is raised.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_RaisesAFullPageWithoutATotal()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(null, OtherLines(AuthorizeNetRequests.PageSize)));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.UnusableAnswer, ex.Kind);
    }

    /// <summary>A short page without a total is the whole list, and an empty list without a total is empty.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_ReadsAShortPageWithoutATotalAsTheWholeList()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(null, AuthorizeNetSamples.Line("declined")));
        handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        var found = await ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference,
            CancellationToken.None);

        Assert.Equal("declined", Assert.Single(found).Status);
    }

    /// <summary>The settled batches asked for are the last thirty days up to now, inside the 31 days Authorize.Net
    /// allows.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_AsksForTheLastThirtyDaysOfBatches()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        await ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference, CancellationToken.None);

        using var content = handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.SettledBatchListRequest).Content();
        Assert.Equal("2026-10-13T10:00:00Z", content.RootElement.GetProperty("firstSettlementDate").GetString());
        Assert.Equal("2026-11-12T10:00:00Z", content.RootElement.GetProperty("lastSettlementDate").GetString());
    }

    /// <summary>A batch without an id is an unusable answer, not a batch to skip.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_RaisesABatchWithoutAnId()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList(" "));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference, CancellationToken.None));

        Assert.Equal(AuthorizeNetFailureKind.UnusableAnswer, ex.Kind);
    }

    /// <summary>A message code that is not a short run of letters and digits is not repeated anywhere.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindTransactionsAsync_DoesNotRepeATextPassedOffAsACode()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.Error("see " + AuthorizeNetSamples.Detail));

        var ex = await Assert.ThrowsAsync<AuthorizeNetApiException>(
            () => ClientFor(handler).FindTransactionsAsync(AuthorizeNetSamples.Reference, CancellationToken.None));

        Assert.Null(ex.Code);
        Assert.DoesNotContain(AuthorizeNetSamples.Detail, ex.ToString(), StringComparison.Ordinal);
    }
}
