using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// The API login id and transaction key of one environment. It is a class and not a record on purpose: a record prints
/// its members, and a credential must never reach a log line, an exception message or a debugger view through
/// <see cref="object.ToString"/>.
/// </summary>
internal sealed class AuthorizeNetCredentials
{
    /// <summary>Initializes the credentials.</summary>
    /// <param name="loginId">The API login id of the environment.</param>
    /// <param name="transactionKey">The transaction key of the environment.</param>
    /// <exception cref="ArgumentException"><paramref name="loginId"/> or <paramref name="transactionKey"/> is null,
    /// empty or white space.</exception>
    public AuthorizeNetCredentials(string loginId, string transactionKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(loginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(transactionKey);

        LoginId = loginId;
        TransactionKey = transactionKey;
    }

    /// <summary>Gets the API login id; sent to Authorize.Net only, never written anywhere else.</summary>
    public string LoginId { get; }

    /// <summary>Gets the transaction key; sent to Authorize.Net only, never written anywhere else.</summary>
    public string TransactionKey { get; }

    /// <summary>Describes the credentials with the shared mask in place of both values.</summary>
    /// <returns>A fixed text.</returns>
    public override string ToString()
    {
        return $"{nameof(AuthorizeNetCredentials)} {{ {SecretMask.Text} }}";
    }
}
