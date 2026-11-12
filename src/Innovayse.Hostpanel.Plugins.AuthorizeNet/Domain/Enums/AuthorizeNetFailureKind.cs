namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

/// <summary>
/// What kind of failure a call to Authorize.Net ended in, so a caller decides from the kind and never from a message.
/// The values start at 1; 0 is not valid. New kinds are only ever appended.
/// </summary>
public enum AuthorizeNetFailureKind
{
    /// <summary>Authorize.Net answered with a result other than <c>Ok</c>, or did not approve a refund.</summary>
    Refused = 1,

    /// <summary>Authorize.Net answered with an HTTP status other than 200.</summary>
    HttpStatus = 2,

    /// <summary>The answer was not readable, was not complete, or was larger than the plugin reads.</summary>
    UnusableAnswer = 3,

    /// <summary>A list holds more transactions than the plugin is willing to read.</summary>
    ListTooLong = 4,

    /// <summary>The connection was refused or dropped, or the answer came from an unexpected address.</summary>
    Unreachable = 5,

    /// <summary>The call did not finish before its deadline.</summary>
    TimedOut = 6,
}
