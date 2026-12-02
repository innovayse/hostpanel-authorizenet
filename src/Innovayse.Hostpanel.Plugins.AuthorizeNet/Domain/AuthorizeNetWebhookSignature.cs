using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// Checks the <c>X-ANET-Signature</c> of a webhook: <c>sha512=</c> followed by the hexadecimal HMAC SHA-512 of the raw
/// request body, made with the account's Signature Key used as text. Authorize.Net writes the digest in upper case, so
/// the hexadecimal digits are compared without regard to case. The comparison takes the same time whatever the two
/// texts share. Documented at https://developer.authorize.net/api/reference/features/webhooks.html.
/// </summary>
internal static class AuthorizeNetWebhookSignature
{
    /// <summary>The name of the header that carries the signature.</summary>
    public const string HeaderName = "X-ANET-Signature";

    /// <summary>The text that starts the header value.</summary>
    public const string Prefix = "sha512=";

    /// <summary>The length of a hexadecimal SHA-512 digest.</summary>
    public const int HexLength = 128;

    /// <summary>Computes the header value Authorize.Net sends for a body.</summary>
    /// <param name="body">The raw request body, byte for byte as it arrived.</param>
    /// <param name="signatureKey">The Signature Key; never written to a log or a message.</param>
    /// <returns>The prefix and the 128 character upper case hexadecimal digest.</returns>
    public static string Compute(ReadOnlySpan<byte> body, string signatureKey)
    {
        var digest = HMACSHA512.HashData(Encoding.UTF8.GetBytes(signatureKey), body);
        return Prefix + Convert.ToHexString(digest);
    }

    /// <summary>Tells whether a header value is the one a body and a key give.</summary>
    /// <param name="body">The raw request body, byte for byte as it arrived.</param>
    /// <param name="header">The header value; may be <see langword="null"/> when the header is missing.</param>
    /// <param name="signatureKey">The Signature Key; never written to a log or a message.</param>
    /// <returns><see langword="true"/> when the header carries the prefix and the digest of the body.</returns>
    public static bool IsValid(ReadOnlySpan<byte> body, string? header, string signatureKey)
    {
        if (header is null
            || header.Length != Prefix.Length + HexLength
            || !header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Compute(body, signatureKey)[Prefix.Length..]);
        var received = Encoding.UTF8.GetBytes(header[Prefix.Length..].ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }
}
