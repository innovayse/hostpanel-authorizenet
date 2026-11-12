using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>
/// The response and error codes this plugin can receive, each with what it means for a refusal. Every code is taken
/// from
/// Authorize.Net's published list at https://developer.authorize.net/api/reference/responseCodes.html and none is
/// invented. A code that is not in the table is not a refusal this plugin understands, so it is never classified.
/// </summary>
internal static class AuthorizeNetResponseCodes
{
    /// <summary>The codes of the <c>messages</c> block and of a transaction error, and their meaning.</summary>
    private static readonly Dictionary<string, AuthorizeNetRefusal> Documented = new(StringComparer.Ordinal)
    {
        // Message codes (E and I prefixes).
        ["E00001"] = AuthorizeNetRefusal.Temporary,
        ["E00003"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00005"] = AuthorizeNetRefusal.Credentials,
        ["E00006"] = AuthorizeNetRefusal.Credentials,
        ["E00007"] = AuthorizeNetRefusal.Credentials,
        ["E00008"] = AuthorizeNetRefusal.Credentials,
        ["E00009"] = AuthorizeNetRefusal.Credentials,
        ["E00010"] = AuthorizeNetRefusal.Credentials,
        ["E00011"] = AuthorizeNetRefusal.Credentials,
        ["E00013"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00014"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00015"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00016"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00027"] = AuthorizeNetRefusal.Rejected,
        ["E00040"] = AuthorizeNetRefusal.NotFound,
        ["E00041"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00049"] = AuthorizeNetRefusal.Temporary,
        ["E00053"] = AuthorizeNetRefusal.Temporary,
        ["E00059"] = AuthorizeNetRefusal.Credentials,
        ["E00060"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00066"] = AuthorizeNetRefusal.InvalidRequest,
        ["E00094"] = AuthorizeNetRefusal.InvalidRequest,

        // Transaction response reason codes (numeric).
        ["2"] = AuthorizeNetRefusal.Rejected,
        ["3"] = AuthorizeNetRefusal.Rejected,
        ["4"] = AuthorizeNetRefusal.Rejected,
        ["5"] = AuthorizeNetRefusal.InvalidRequest,
        ["11"] = AuthorizeNetRefusal.Duplicate,
        ["13"] = AuthorizeNetRefusal.Credentials,
        ["15"] = AuthorizeNetRefusal.NotFound,
        ["16"] = AuthorizeNetRefusal.NotFound,
        ["19"] = AuthorizeNetRefusal.Temporary,
        ["20"] = AuthorizeNetRefusal.Temporary,
        ["21"] = AuthorizeNetRefusal.Temporary,
        ["22"] = AuthorizeNetRefusal.Temporary,
        ["23"] = AuthorizeNetRefusal.Temporary,
        ["25"] = AuthorizeNetRefusal.Temporary,
        ["26"] = AuthorizeNetRefusal.Temporary,
        ["32"] = AuthorizeNetRefusal.Credentials,
        ["47"] = AuthorizeNetRefusal.InvalidRequest,
        ["49"] = AuthorizeNetRefusal.InvalidRequest,
        ["50"] = AuthorizeNetRefusal.NotRefundable,
        ["51"] = AuthorizeNetRefusal.NotRefundable,
        ["54"] = AuthorizeNetRefusal.NotRefundable,
        ["55"] = AuthorizeNetRefusal.NotRefundable,
        ["57"] = AuthorizeNetRefusal.Temporary,
        ["58"] = AuthorizeNetRefusal.Temporary,
        ["59"] = AuthorizeNetRefusal.Temporary,
        ["60"] = AuthorizeNetRefusal.Temporary,
    };

    /// <summary>Looks a code up in the table of documented codes.</summary>
    /// <param name="code">The code as Authorize.Net sent it; may be <see langword="null"/>.</param>
    /// <param name="refusal">The meaning of the code when it is documented.</param>
    /// <returns><see langword="true"/> when the code is in the table; an unknown code is never classified.</returns>
    public static bool TryClassify(string? code, out AuthorizeNetRefusal refusal)
    {
        refusal = default;
        return code is not null && Documented.TryGetValue(code, out refusal);
    }
}
