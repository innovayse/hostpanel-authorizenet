using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>What the transactions made under one payment reference add up to.</summary>
/// <param name="Kind">
/// <see cref="AuthorizeNetStatusKind.Paid"/> when exactly one transaction was captured, <see
/// cref="AuthorizeNetStatusKind.Declined"/>
/// when every transaction was refused, voided or lapsed, and <see cref="AuthorizeNetStatusKind.Pending"/> otherwise,
/// including when there is none.
/// </param>
/// <param name="TransactionId">The id of the captured transaction; set only when <paramref name="Kind"/> is
/// paid.</param>
/// <param name="RawStatus">The status word of the transaction the decision rests on, or <see langword="null"/> when
/// there is none.</param>
internal sealed record AuthorizeNetMatch(AuthorizeNetStatusKind Kind, string? TransactionId, string? RawStatus);
