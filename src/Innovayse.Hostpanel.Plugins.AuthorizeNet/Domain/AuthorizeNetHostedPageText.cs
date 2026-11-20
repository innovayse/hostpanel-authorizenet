namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>The two button labels of the hosted payment page in one language.</summary>
/// <param name="Return">The label of the button that sends the payer back to the host from the receipt page.</param>
/// <param name="Cancel">The label of the button that sends the payer back to the host from the payment form.</param>
internal sealed record AuthorizeNetHostedPageText(string Return, string Cancel);
