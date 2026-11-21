namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>The payer's name as the two fields the Authorize.Net billing address takes.</summary>
/// <param name="FirstName">Everything before the last word of the name, or <see langword="null"/> for a one word
/// name.</param>
/// <param name="LastName">The last word of the name, or the whole name when it is one word.</param>
internal sealed record AuthorizeNetBillingName(string? FirstName, string LastName);
