using System.Net;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;

/// <summary>
/// A call to Authorize.Net failed: Authorize.Net refused it, answered with something unreadable or incomplete, or did
/// not answer. It carries the <see cref="Kind"/> and never an inner exception, because the inner message of a
/// transport fault can hold the address and the query. The message names the operation, the kind, the HTTP status and
/// Authorize.Net's message code, and nothing else: no message text, no credential, no token and no payer data.
/// </summary>
public sealed class AuthorizeNetApiException : Exception
{
    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create payment</c>.</param>
    /// <param name="kind">What kind of failure it was.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/> when there was none.</param>
    /// <param name="code">
    /// Authorize.Net's message code, for example <c>E00007</c>, or <see langword="null"/> when there is none.
    /// </param>
    /// <param name="refusal">What the documented code of a refusal means, or <see langword="null"/>.</param>
    public AuthorizeNetApiException(
        string operation,
        AuthorizeNetFailureKind kind,
        HttpStatusCode? httpStatus = null,
        string? code = null,
        AuthorizeNetRefusal? refusal = null)
        : base(BuildMessage(operation, kind, httpStatus, code))
    {
        Refusal = refusal;
        Kind = kind;
        HttpStatus = httpStatus;
        Code = code;
    }

    /// <summary>Gets what kind of failure it was.</summary>
    public AuthorizeNetFailureKind Kind { get; }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when the failure produced none.</summary>
    public HttpStatusCode? HttpStatus { get; }

    /// <summary>Gets what the documented code of a refusal means, or <see langword="null"/>.</summary>
    public AuthorizeNetRefusal? Refusal { get; }

    /// <summary>Gets Authorize.Net's message code, or <see langword="null"/>.</summary>
    public string? Code { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">What kind of failure it was.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="code">The code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(
        string operation,
        AuthorizeNetFailureKind kind,
        HttpStatusCode? httpStatus,
        string? code)
    {
        var status = httpStatus is { } known ? $" HTTP {(int)known}" : string.Empty;
        var name = string.IsNullOrEmpty(code) ? string.Empty : $" {code}";
        return $"Authorize.Net {operation} failed: {kind}{status}{name}.";
    }
}
