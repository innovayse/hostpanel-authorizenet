using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// The identifiers this plugin sends to and reads from Authorize.Net: the payment reference (the host's order number,
/// kept
/// by Authorize.Net as the invoice number), the transaction id Authorize.Net assigns, and the reference of a refund.
/// </summary>
internal static class AuthorizeNetReferences
{
    /// <summary>The longest invoice number Authorize.Net accepts, in characters.</summary>
    public const int MaxReferenceLength = 20;

    /// <summary>The longest transaction id this plugin accepts, in digits.</summary>
    private const int MaxTransactionIdLength = 20;

    /// <summary>The first character of a refund reference, which marks it as the reference of a refund.</summary>
    private const char RefundPrefix = 'R';

    /// <summary>How many hexadecimal digits of the digest follow the refund prefix; prefix and digits fill the invoice
    /// number.</summary>
    private const int RefundDigestLength = MaxReferenceLength - 1;

    /// <summary>
    /// Tells whether a text can be the reference of a payment: one to twenty letters, digits, dots, hyphens or
    /// underscores.
    /// That is also what the plugin store accepts in a key, so a reference can never reach it in another form.
    /// </summary>
    /// <param name="reference">The text to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is a usable reference.</returns>
    public static bool IsValidReference(string? reference)
    {
        return !string.IsNullOrEmpty(reference)
            && reference.Length <= MaxReferenceLength
            && reference.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_');
    }

    /// <summary>Tells whether a text can be a transaction id: one or more digits, not all zero.</summary>
    /// <param name="transactionId">The text to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is a transaction id Authorize.Net could have assigned.</returns>
    public static bool IsValidTransactionId(string? transactionId)
    {
        return !string.IsNullOrEmpty(transactionId)
            && transactionId.Length <= MaxTransactionIdLength
            && transactionId.All(char.IsAsciiDigit)
            && transactionId.Any(c => c != '0');
    }

    /// <summary>
    /// Builds the reference a refund is stored under at Authorize.Net, from the host's stable refund id. Authorize.Net
    /// has no
    /// idempotency key, so the plugin stamps the refund with this invoice number and looks it up before it sends a
    /// refund
    /// again. The invoice number holds twenty characters and the refund id up to sixty-four, so the id is digested
    /// whole.
    /// </summary>
    /// <param name="refundId">The host's refund id, opaque ASCII of at most 64 characters.</param>
    /// <returns>The reference: the prefix and nineteen hexadecimal digits of the SHA-256 digest of the id.</returns>
    /// <exception cref="ArgumentException"><paramref name="refundId"/> is null, empty or white space.</exception>
    public static string ForRefund(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refundId))).ToLowerInvariant();
        return RefundPrefix + digest[..RefundDigestLength];
    }
}
