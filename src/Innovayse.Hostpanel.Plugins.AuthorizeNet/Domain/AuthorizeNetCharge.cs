using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>The outcome of a charge of a stored card, free of any wire format.</summary>
/// <param name="Kind">How the charge ended.</param>
/// <param name="TransactionId">The transaction id Authorize.Net assigned, or <see langword="null"/> when the answer has
/// no usable one.</param>
internal sealed record AuthorizeNetCharge(AuthorizeNetChargeKind Kind, string? TransactionId);
