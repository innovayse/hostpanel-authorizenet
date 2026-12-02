using System.Text;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The check of the webhook signature: <c>sha512=</c> and the HMAC SHA-512 of the raw body made with the
/// Signature Key.</summary>
public sealed class AuthorizeNetWebhookSignatureTests
{
    /// <summary>The body the tests sign.</summary>
    private static readonly string Body = AuthorizeNetWebhookSamples.Body();

    /// <summary>Turns a body into the bytes of a request.</summary>
    /// <param name="text">The body text.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>The signature an independent implementation gives for the body is accepted, and the plugin computes the
    /// same value.</summary>
    [Fact]
    public void IsValid_TheSignatureOfTheBody_IsAccepted()
    {
        var header = AuthorizeNetWebhookSamples.Sign(Body);

        var expectedLength = AuthorizeNetWebhookSignature.Prefix.Length
            + AuthorizeNetWebhookSignature.HexLength;
        Assert.Equal(expectedLength, header.Length);
        Assert.Equal(header, AuthorizeNetWebhookSignature.Compute(Bytes(Body), GatewayHarness.SandboxSignatureKey));
        Assert.True(AuthorizeNetWebhookSignature.IsValid(Bytes(Body), header, GatewayHarness.SandboxSignatureKey));
    }

    /// <summary>The digest is accepted in lower case too, because the vendor's case is not part of the
    /// contract.</summary>
    [Fact]
    public void IsValid_TheDigestInLowerCase_IsAccepted()
    {
        var header = "sha512=" + AuthorizeNetWebhookSamples.Sign(Body)["sha512=".Length..].ToLowerInvariant();

        Assert.True(AuthorizeNetWebhookSignature.IsValid(Bytes(Body), header, GatewayHarness.SandboxSignatureKey));
    }

    /// <summary>A body changed by one byte no longer matches its signature.</summary>
    [Fact]
    public void IsValid_OneByteChanged_IsRefused()
    {
        var header = AuthorizeNetWebhookSamples.Sign(Body);

        Assert.False(
            AuthorizeNetWebhookSignature.IsValid(Bytes(Body + " "), header, GatewayHarness.SandboxSignatureKey));
    }

    /// <summary>A signature made with another key is refused.</summary>
    [Fact]
    public void IsValid_AnotherKey_IsRefused()
    {
        var header = AuthorizeNetWebhookSamples.Sign(Body, "another-signature-key");

        Assert.False(AuthorizeNetWebhookSignature.IsValid(Bytes(Body), header, GatewayHarness.SandboxSignatureKey));
    }

    /// <summary>A missing header, an empty one, a bare digest, one that is too short, one with another prefix and one
    /// with trailing text are all refused.</summary>
    /// <param name="variant">Which wrong header to build.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("bare")]
    [InlineData("short")]
    [InlineData("otherPrefix")]
    [InlineData("trailing")]
    public void IsValid_ABadHeader_IsRefused(string variant)
    {
        var header = AuthorizeNetWebhookSamples.Sign(Body);
        var digest = header["sha512=".Length..];
        var value = variant switch
        {
            "missing" => null,
            "empty" => string.Empty,
            "bare" => digest,
            "short" => header[..^1],
            "otherPrefix" => "sha256=" + digest,
            _ => header + "0",
        };

        Assert.False(AuthorizeNetWebhookSignature.IsValid(Bytes(Body), value, GatewayHarness.SandboxSignatureKey));
    }
}
