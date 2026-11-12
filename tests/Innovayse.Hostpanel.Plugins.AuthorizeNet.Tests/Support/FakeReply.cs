using System.Net;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>One canned answer of the fake Authorize.Net.</summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="ByteOrderMark">Whether the body starts with the UTF-8 byte order mark Authorize.Net writes before its
/// JSON.</param>
/// <param name="Failure">An exception to throw instead of answering, standing in for a broken connection, or <see
/// langword="null"/>.</param>
internal sealed record FakeReply(HttpStatusCode Status, string Body, bool ByteOrderMark, Exception? Failure);
