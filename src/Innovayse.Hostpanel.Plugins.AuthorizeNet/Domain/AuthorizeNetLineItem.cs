namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

/// <summary>One line item of the hosted payment page, already written the way Authorize.Net takes it.</summary>
/// <param name="ItemId">The position of the line on the invoice, from 1, which is the item id.</param>
/// <param name="Name">The line description cut to the length of the item name.</param>
/// <param name="Description">The line description cut to the length of the item description.</param>
/// <param name="Quantity">The quantity as invariant decimal text, with at most four decimals.</param>
/// <param name="UnitPrice">The price of one unit as the decimal text of the currency.</param>
internal sealed record AuthorizeNetLineItem(
    string ItemId, string Name, string Description, string Quantity, string UnitPrice);
