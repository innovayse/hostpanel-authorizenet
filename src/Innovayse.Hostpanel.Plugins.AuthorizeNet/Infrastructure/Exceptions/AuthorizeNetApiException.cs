using System.Net;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure.Exceptions;

/// <summary>
/// A call to Authorize.Net failed: Authorize.Net refused it, answered with something unreadable or incomplete, or did not
/// answer. The message names the operation, the HTTP status and Authorize.Net's message code, and nothing else: no message
/// text, no credential, no token and no payer data.
/// </summary>
public sealed class AuthorizeNetApiException : Exception
{
    /// <summary>The <see cref="Code"/> of an answer that was not readable or not complete.</summary>
    public const string UnusableAnswer = "unusable-answer";

    /// <summary>The <see cref="Code"/> of a list that holds more transactions than the plugin is willing to read.</summary>
    public const string ListTooLong = "list-too-long";

    /// <summary>Initializes the exception.</summary>
    /// <param name="operation">What was being done, for example <c>create payment</c>.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/> when there was none (a timeout or a broken connection).</param>
    /// <param name="code">Authorize.Net's message code, for example <c>E00007</c>, one of this class's codes, or <see langword="null"/> when there is none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public AuthorizeNetApiException(string operation, HttpStatusCode? httpStatus, string? code, Exception? innerException = null)
        : base(BuildMessage(operation, httpStatus, code), innerException)
    {
        HttpStatus = httpStatus;
        Code = code;
    }

    /// <summary>Gets the HTTP status, or <see langword="null"/> when the failure produced none.</summary>
    public HttpStatusCode? HttpStatus { get; }

    /// <summary>Gets Authorize.Net's message code, one of this class's codes, or <see langword="null"/>.</summary>
    public string? Code { get; }

    /// <summary>Builds the message from the parts that are safe to show.</summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="code">The code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, HttpStatusCode? httpStatus, string? code)
    {
        var status = httpStatus is { } known ? $"HTTP {(int)known}" : "no usable response";
        var name = string.IsNullOrEmpty(code) ? string.Empty : $" {code}";
        return $"Authorize.Net {operation} failed: {status}{name}.";
    }
}
