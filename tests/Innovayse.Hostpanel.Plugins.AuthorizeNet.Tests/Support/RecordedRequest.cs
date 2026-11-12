using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>One request the plugin sent to the fake Authorize.Net, captured for assertions.</summary>
/// <param name="Host">The host the request was addressed to, for example <c>apitest.authorize.net</c>.</param>
/// <param name="Root">The name of the request, the single root member of the JSON body, for example
/// <c>getTransactionDetailsRequest</c>.</param>
/// <param name="Body">The request body text.</param>
internal sealed record RecordedRequest(string Host, string Root, string Body)
{
    /// <summary>Reads the member of the request that holds its content.</summary>
    /// <returns>A parsed copy of the content of the root member; the caller disposes it.</returns>
    public JsonDocument Content()
    {
        using var document = JsonDocument.Parse(Body);
        return JsonDocument.Parse(document.RootElement.GetProperty(Root).GetRawText());
    }
}
