using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>
/// The fake Authorize.Net: answers canned JSON per request name and records every request. Every call goes to one
/// address,
/// so a route is the name of the request, the single root member of its body. A route with several replies answers them
/// in
/// order and repeats the last one; a request nobody set up fails the test loudly.
/// </summary>
internal sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    /// <summary>The queued replies per request name.</summary>
    private readonly Dictionary<string, Queue<FakeReply>> _routes = new();

    /// <summary>Gets every request received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Sets up the reply a request name gives; later calls for the same name add to its sequence.</summary>
    /// <param name="root">The name of the request, for example <c>getTransactionDetailsRequest</c>.</param>
    /// <param name="body">The JSON body to answer.</param>
    /// <param name="status">The status to answer.</param>
    /// <param name="byteOrderMark">Whether the body starts with the UTF-8 byte order mark.</param>
    public void Reply(string root, string body, HttpStatusCode status = HttpStatusCode.OK, bool byteOrderMark = false)
    {
        Enqueue(root, new FakeReply(status, body, byteOrderMark, null));
    }

    /// <summary>Sets up a request name to fail the way a broken connection does.</summary>
    /// <param name="root">The name of the request.</param>
    /// <param name="failure">The exception to throw.</param>
    public void Fail(string root, Exception failure)
    {
        Enqueue(root, new FakeReply(HttpStatusCode.OK, string.Empty, false, failure));
    }

    /// <summary>Counts the requests received under a name.</summary>
    /// <param name="root">The name of the request.</param>
    /// <returns>How many requests came.</returns>
    public int Count(string root)
    {
        return Requests.Count(r => r.Root == root);
    }

    /// <summary>Adds a reply to the sequence of a request name.</summary>
    /// <param name="root">The name of the request.</param>
    /// <param name="reply">The reply.</param>
    private void Enqueue(string root, FakeReply reply)
    {
        if (!_routes.TryGetValue(root, out var queue))
        {
            queue = new Queue<FakeReply>();
            _routes[root] = queue;
        }

        queue.Enqueue(reply);
    }

    /// <summary>Answers a request from the canned routes and records it.</summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The canned response.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement.EnumerateObject().Single().Name;
        Requests.Add(new RecordedRequest(request.RequestUri?.Host ?? string.Empty, root, body));

        if (!_routes.TryGetValue(root, out var queue))
        {
            throw new InvalidOperationException($"The fake Authorize.Net has no reply for {root}.");
        }

        var reply = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        if (reply.Failure is not null)
        {
            throw reply.Failure;
        }

        var bytes = Encoding.UTF8.GetBytes(reply.Body);
        if (reply.ByteOrderMark)
        {
            bytes = [.. Encoding.UTF8.GetPreamble(), .. bytes];
        }

        return new HttpResponseMessage(reply.Status)
        {
            Content = new ByteArrayContent(bytes),
            RequestMessage = request,
        };
    }
}
