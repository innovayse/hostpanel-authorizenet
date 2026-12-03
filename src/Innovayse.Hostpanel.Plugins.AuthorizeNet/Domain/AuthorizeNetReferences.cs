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

    /// <summary>The first character of a stored charge reference; it marks the reference of a charge.</summary>
    private const char ChargePrefix = 'C';

    /// <summary>The first character of a customer id made from a client reference that does not fit.</summary>
    private const char CustomerPrefix = 'U';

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

        return RefundPrefix + Digest(refundId);
    }

    /// <summary>
    /// Builds the reference a stored card charge is stamped with at Authorize.Net, from the host's idempotency key.
    /// Authorize.Net has no idempotency key, so a retry of the same attempt finds the charge by this invoice number
    /// before it sends anything. The key holds up to sixty-four characters and the invoice number twenty, so the key
    /// is digested whole.
    /// </summary>
    /// <param name="idempotencyKey">The host's idempotency key of the attempt.</param>
    /// <returns>The reference: the prefix and nineteen hexadecimal digits of the SHA-256 digest of the key.</returns>
    /// <exception cref="ArgumentException"><paramref name="idempotencyKey"/> is null, empty or white space.</exception>
    public static string ForCharge(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);

        return ChargePrefix + Digest(idempotencyKey);
    }

    /// <summary>
    /// Builds the merchant customer id of a customer profile from the host's client reference: the reference itself
    /// when it fits the field (letters and digits, at most twenty), else a digest of it, so a long reference is never
    /// cut into the id of another client.
    /// </summary>
    /// <param name="clientReference">The host's client reference.</param>
    /// <returns>The merchant customer id, at most twenty characters.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="clientReference"/> is null, empty or white space.
    /// </exception>
    public static string ForCustomer(string clientReference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientReference);

        return AuthorizeNetPayers.UsableCustomerId(clientReference) ?? CustomerPrefix + Digest(clientReference);
    }

    /// <summary>
    /// Tells whether a text can be an id of a customer profile or of a payment profile: one or more digits, not all
    /// zero, as Authorize.Net assigns them.
    /// </summary>
    /// <param name="profileId">The text to check; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is a profile id Authorize.Net could have assigned.</returns>
    public static bool IsValidProfileId(string? profileId)
    {
        return IsValidTransactionId(profileId);
    }

    /// <summary>Digests a text into the hexadecimal digits that follow the prefix of a reference.</summary>
    /// <param name="text">The text.</param>
    /// <returns>Nineteen lower case hexadecimal digits of the SHA-256 digest.</returns>
    private static string Digest(string text)
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        return digest[..RefundDigestLength];
    }
}
