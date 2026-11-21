using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>The line items of the hosted payment page, sent whole or not at all.</summary>
public sealed class AuthorizeNetLineItemsTests
{
    /// <summary>The US dollar, the currency of the sample payments.</summary>
    private static readonly AuthorizeNetCurrency Usd = AuthorizeNetCurrencies.FromAlpha("USD")!;

    /// <summary>Lines that add up to the amount are written the way Authorize.Net takes them, in order.</summary>
    [Fact]
    public void From_WritesLinesThatAddUp()
    {
        var items = AuthorizeNetLineItems.From(
            [new PaymentInvoiceLine("Hosting", 1.5m, 400), new PaymentInvoiceLine("Domain", 1, 400)], 1000, Usd);

        Assert.NotNull(items);
        Assert.Equal(
            new AuthorizeNetLineItem("1", "Hosting", "Hosting", "1.5", "4.00"), items[0]);
        Assert.Equal("2", items[1].ItemId);
    }

    /// <summary>A description is cut to 31 characters for the name and kept to 255 for the description.</summary>
    [Fact]
    public void From_CutsTheNameAndTheDescriptionToTheirFields()
    {
        var items = AuthorizeNetLineItems.From([new PaymentInvoiceLine(new string('x', 300), 1, 100)], 100, Usd);

        Assert.NotNull(items);
        Assert.Equal(31, items[0].Name.Length);
        Assert.Equal(255, items[0].Description.Length);
    }

    /// <summary>Thirty lines are sent, thirty-one are not cut but left out.</summary>
    [Fact]
    public void From_SendsThirtyLinesAndNoMore()
    {
        PaymentInvoiceLine[] Lines(int count)
        {
            return Enumerable.Range(0, count).Select(_ => new PaymentInvoiceLine("Item", 1, 100)).ToArray();
        }

        Assert.NotNull(AuthorizeNetLineItems.From(Lines(30), 3000, Usd));
        Assert.Null(AuthorizeNetLineItems.From(Lines(31), 3100, Usd));
    }

    /// <summary>A list that does not add up, or holds a line Authorize.Net cannot take, is left out whole.</summary>
    /// <param name="description">The line description.</param>
    /// <param name="quantity">The line quantity.</param>
    /// <param name="unitAmountMinor">The line unit price in minor units.</param>
    /// <param name="amountMinor">The amount charged.</param>
    [Theory]
    [InlineData("Hosting", 1, 400, 401)]
    [InlineData("Hosting", 1, 400, 399)]
    [InlineData(" ", 1, 400, 400)]
    [InlineData("Hosting", 0, 400, 0)]
    [InlineData("Hosting", 1, 0, 400)]
    [InlineData("Hosting", 1.00001, 400, 400)]
    public void From_LeavesOutALineListThatIsNotExact(
        string description, double quantity, long unitAmountMinor, long amountMinor)
    {
        var line = new PaymentInvoiceLine(description, (decimal)quantity, unitAmountMinor);

        Assert.Null(AuthorizeNetLineItems.From([line], amountMinor, Usd));
    }

    /// <summary>No lines at all give nothing.</summary>
    [Fact]
    public void From_WithoutLines_GivesNothing()
    {
        Assert.Null(AuthorizeNetLineItems.From(null, 100, Usd));
        Assert.Null(AuthorizeNetLineItems.From([], 100, Usd));
    }
}
