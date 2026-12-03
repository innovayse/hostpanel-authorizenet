using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Infrastructure;

/// <summary>The JSON bodies the plugin sends: the members and their order, the credentials block every request starts
/// with, and what each request leaves out.</summary>
public sealed class AuthorizeNetRequestsTests
{
    /// <summary>The credentials every body is built with; tests assert where they appear.</summary>
    private static readonly AuthorizeNetCredentials Credentials = new("login-synthetic", "key-synthetic");

    /// <summary>The US dollar, the currency of the sample payments.</summary>
    private static readonly AuthorizeNetCurrency Usd = AuthorizeNetCurrencies.FromAlpha("USD")!;

    /// <summary>The instruction every hosted page body is built from.</summary>
    private static readonly PaymentInstruction Instruction = new(
        AuthorizeNetSamples.Reference, 1050, "https://shop.example.test/back", "Invoice 12", null);

    /// <summary>Parses a body and returns the content of its root member.</summary>
    /// <param name="body">The body.</param>
    /// <param name="root">The expected name of the root member.</param>
    /// <returns>The parsed content; the caller disposes it.</returns>
    private static JsonDocument Content(string body, string root)
    {
        using var document = JsonDocument.Parse(body);
        var member = Assert.Single(document.RootElement.EnumerateObject());
        Assert.Equal(root, member.Name);
        return JsonDocument.Parse(member.Value.GetRawText());
    }

    /// <summary>Builds a hosted page body and returns the content of its root member.</summary>
    /// <param name="instruction">The instruction to build it from.</param>
    /// <returns>The parsed content; the caller disposes it.</returns>
    private static JsonDocument HostedPage(PaymentInstruction instruction)
    {
        return Content(
            AuthorizeNetRequests.HostedPage(Credentials, instruction, Usd), AuthorizeNetRequests.HostedPageRequest);
    }

    /// <summary>Reads the values of the settings of a hosted page body by name.</summary>
    /// <param name="content">The content of the request.</param>
    /// <returns>The setting values, parsed, by setting name.</returns>
    private static Dictionary<string, JsonElement> SettingsOf(JsonDocument content)
    {
        var settings = new Dictionary<string, JsonElement>();
        var list = content.RootElement.GetProperty("hostedPaymentSettings").GetProperty("setting");
        foreach (var setting in list.EnumerateArray())
        {
            var value = JsonDocument.Parse(setting.GetProperty("settingValue").GetString() ?? string.Empty);
            settings[setting.GetProperty("settingName").GetString() ?? string.Empty] = value.RootElement;
        }

        return settings;
    }

    /// <summary>Lists the names of the members of an object, in order.</summary>
    /// <param name="element">The object.</param>
    /// <returns>The names.</returns>
    private static string[] NamesOf(JsonElement element)
    {
        return element.EnumerateObject().Select(p => p.Name).ToArray();
    }

    /// <summary>Every request starts with the credentials block.</summary>
    [Fact]
    public void EveryRequest_StartsWithTheCredentialsBlock()
    {
        var bodies = new[]
        {
            (AuthorizeNetRequests.TransactionDetailsRequest, AuthorizeNetRequests.TransactionDetails(Credentials, "1")),
            (AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetRequests.UnsettledTransactions(Credentials, 1)),
            (AuthorizeNetRequests.MerchantDetailsRequest, AuthorizeNetRequests.MerchantDetails(Credentials)),
            (AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetRequests.Void(Credentials, "1")),
        };

        foreach (var (root, body) in bodies)
        {
            using var content = Content(body, root);
            var first = content.RootElement.EnumerateObject().First();
            Assert.Equal("merchantAuthentication", first.Name);
            Assert.Equal("login-synthetic", first.Value.GetProperty("name").GetString());
            Assert.Equal("key-synthetic", first.Value.GetProperty("transactionKey").GetString());
        }
    }

    /// <summary>The hosted page body holds the capture, the order, the return and the card only payment
    /// options.</summary>
    [Fact]
    public void HostedPage_HoldsTheCaptureAndTheSettings()
    {
        using var content = HostedPage(Instruction);

        Assert.Equal(
            new[] { "merchantAuthentication", "transactionRequest", "hostedPaymentSettings" },
            NamesOf(content.RootElement));
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "order" },
            NamesOf(content.RootElement.GetProperty("transactionRequest")));
        var settings = SettingsOf(content);
        Assert.Equal(new[] { "hostedPaymentReturnOptions", "hostedPaymentPaymentOptions" }, settings.Keys.ToArray());
        var payment = settings["hostedPaymentPaymentOptions"];
        Assert.True(payment.GetProperty("cardCodeRequired").GetBoolean());
        Assert.True(payment.GetProperty("showCreditCard").GetBoolean());
        Assert.False(payment.GetProperty("showBankAccount").GetBoolean());
    }

    /// <summary>The payer's e-mail address goes in the customer block after the order, trimmed.</summary>
    [Fact]
    public void HostedPage_WithAPayerEmail_SendsTheCustomerAfterTheOrder()
    {
        using var content = HostedPage(Instruction with { PayerEmail = " payer@example.test " });

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "order", "customer" }, NamesOf(transaction));
        Assert.Equal("payer@example.test", transaction.GetProperty("customer").GetProperty("email").GetString());
    }

    /// <summary>An address that is missing, blank or not a plain address is left out.</summary>
    /// <param name="email">The address the host passed.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not an address")]
    [InlineData("Payer <payer@example.test>")]
    public void HostedPage_WithAnUnusableEmail_LeavesTheCustomerOut(string? email)
    {
        using var content = HostedPage(Instruction with { PayerEmail = email });

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("customer", out _));
    }

    /// <summary>An address longer than 255 characters is left out.</summary>
    [Fact]
    public void HostedPage_WithATooLongEmail_LeavesTheCustomerOut()
    {
        using var content = HostedPage(Instruction with { PayerEmail = new string('a', 250) + "@example.test" });

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("customer", out _));
    }

    /// <summary>The customer reference and the e-mail address share the customer block, the reference first.</summary>
    [Fact]
    public void HostedPage_WithACustomerReference_SendsTheIdBeforeTheEmail()
    {
        using var content = HostedPage(Instruction with { CustomerRef = "cus42", PayerEmail = "payer@example.test" });

        var customer = content.RootElement.GetProperty("transactionRequest").GetProperty("customer");
        Assert.Equal(new[] { "id", "email" }, NamesOf(customer));
        Assert.Equal("cus42", customer.GetProperty("id").GetString());
    }

    /// <summary>A customer reference that does not fit is dropped whole and never cut.</summary>
    [Fact]
    public void HostedPage_WithATooLongCustomerReference_LeavesTheCustomerOut()
    {
        using var content = HostedPage(Instruction with { CustomerRef = new string('c', 21) });

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("customer", out _));
    }

    /// <summary>The payer's name, phone and country prefill the billing address, after the customer.</summary>
    [Fact]
    public void HostedPage_WithPayerDetails_SendsTheBillingAddressLast()
    {
        using var content = HostedPage(Instruction with
        {
            PayerEmail = "payer@example.test",
            PayerName = "Ann Marie Smith",
            PayerPhone = "+1 555 0100",
            BillingCountry = "us",
        });

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "order", "customer", "billTo" }, NamesOf(transaction));
        var billTo = transaction.GetProperty("billTo");
        Assert.Equal(new[] { "firstName", "lastName", "country", "phoneNumber" }, NamesOf(billTo));
        Assert.Equal("Ann Marie", billTo.GetProperty("firstName").GetString());
        Assert.Equal("Smith", billTo.GetProperty("lastName").GetString());
        Assert.Equal("+1 555 0100", billTo.GetProperty("phoneNumber").GetString());
        Assert.Equal("US", billTo.GetProperty("country").GetString());
    }

    /// <summary>Nothing usable about the payer leaves the billing address out.</summary>
    [Fact]
    public void HostedPage_WithoutUsablePayerDetails_LeavesTheBillingAddressOut()
    {
        using var content = HostedPage(Instruction with
        {
            PayerName = " ",
            PayerPhone = new string('1', 26),
            BillingCountry = "USA",
        });

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("billTo", out _));
    }

    /// <summary>Lines that add up to the amount are sent as line items after the order.</summary>
    [Fact]
    public void HostedPage_WithLinesThatAddUp_SendsTheLineItemsAfterTheOrder()
    {
        using var content = HostedPage(Instruction with
        {
            Lines = [new PaymentInvoiceLine("Hosting", 2, 400), new PaymentInvoiceLine("Domain", 1, 250)],
        });

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(
            new[] { "transactionType", "amount", "currencyCode", "order", "lineItems" }, NamesOf(transaction));
        var items = transaction.GetProperty("lineItems").GetProperty("lineItem").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);
        Assert.Equal(new[] { "itemId", "name", "description", "quantity", "unitPrice" }, NamesOf(items[0]));
        Assert.Equal("1", items[0].GetProperty("itemId").GetString());
        Assert.Equal("Hosting", items[0].GetProperty("name").GetString());
        Assert.Equal("2", items[0].GetProperty("quantity").GetString());
        Assert.Equal("4.00", items[0].GetProperty("unitPrice").GetString());
        Assert.Equal("2.50", items[1].GetProperty("unitPrice").GetString());
    }

    /// <summary>Lines that do not add up to the amount are left out whole.</summary>
    [Fact]
    public void HostedPage_WithLinesThatDoNotAddUp_LeavesTheLineItemsOut()
    {
        using var content = HostedPage(Instruction with { Lines = [new PaymentInvoiceLine("Hosting", 1, 400)] });

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("lineItems", out _));
    }

    /// <summary>The labels of the return and cancel buttons follow the host's language.</summary>
    /// <param name="language">The language the host named.</param>
    /// <param name="returnText">The label the return button must carry.</param>
    /// <param name="cancelText">The label the cancel button must carry.</param>
    [Theory]
    [InlineData(null, "Continue", "Cancel")]
    [InlineData("ru", "Продолжить", "Отмена")]
    [InlineData("hy", "Շարունակել", "Չեղարկել")]
    public void HostedPage_LabelsTheButtonsInTheLanguageOfTheHost(
        string? language, string returnText, string cancelText)
    {
        using var content = HostedPage(Instruction with { Language = language });

        var options = SettingsOf(content)["hostedPaymentReturnOptions"];
        Assert.Equal(returnText, options.GetProperty("urlText").GetString());
        Assert.Equal(cancelText, options.GetProperty("cancelUrlText").GetString());
        Assert.True(options.GetProperty("showReceipt").GetBoolean());
    }

    /// <summary>A description that is blank is left out of the order.</summary>
    [Fact]
    public void HostedPage_WithoutADescription_HasNoneInTheOrder()
    {
        using var content = HostedPage(Instruction with { Description = " " });

        var order = content.RootElement.GetProperty("transactionRequest").GetProperty("order");
        Assert.Equal(new[] { "invoiceNumber" }, NamesOf(order));
    }

    /// <summary>The details request carries the transaction id as <c>transId</c>.</summary>
    [Fact]
    public void TransactionDetails_CarriesTheTransactionId()
    {
        using var content = Content(
            AuthorizeNetRequests.TransactionDetails(Credentials, "2149186960"),
            AuthorizeNetRequests.TransactionDetailsRequest);

        Assert.Equal("2149186960", content.RootElement.GetProperty("transId").GetString());
    }

    /// <summary>A list request asks for the newest first, a page of 1000 lines, and the page it was given.</summary>
    [Fact]
    public void ListRequests_SortNewestFirstAndPageByThousand()
    {
        using var unsettled = Content(
            AuthorizeNetRequests.UnsettledTransactions(Credentials, 3), AuthorizeNetRequests.UnsettledListRequest);
        using var batch = Content(
            AuthorizeNetRequests.BatchTransactions(Credentials, "888", 2),
            AuthorizeNetRequests.BatchTransactionsRequest);

        Assert.Equal(new[] { "merchantAuthentication", "sorting", "paging" }, NamesOf(unsettled.RootElement));
        var sorting = unsettled.RootElement.GetProperty("sorting");
        Assert.Equal("submitTimeUTC", sorting.GetProperty("orderBy").GetString());
        Assert.True(sorting.GetProperty("orderDescending").GetBoolean());
        var paging = unsettled.RootElement.GetProperty("paging");
        Assert.Equal(1000, paging.GetProperty("limit").GetInt32());
        Assert.Equal(3, paging.GetProperty("offset").GetInt32());
        Assert.Equal("888", batch.RootElement.GetProperty("batchId").GetString());
        Assert.Equal(2, batch.RootElement.GetProperty("paging").GetProperty("offset").GetInt32());
    }

    /// <summary>The settled batch request carries the date range and asks for no statistics.</summary>
    [Fact]
    public void SettledBatches_CarriesTheRangeWithoutStatistics()
    {
        using var content = Content(
            AuthorizeNetRequests.SettledBatches(Credentials, "2025-01-01T00:00:00Z", "2025-01-30T00:00:00Z"),
            AuthorizeNetRequests.SettledBatchListRequest);

        Assert.False(content.RootElement.GetProperty("includeStatistics").GetBoolean());
        Assert.Equal("2025-01-01T00:00:00Z", content.RootElement.GetProperty("firstSettlementDate").GetString());
        Assert.Equal("2025-01-30T00:00:00Z", content.RootElement.GetProperty("lastSettlementDate").GetString());
    }

    /// <summary>The refund names the settled transaction, the masked card and its own invoice number.</summary>
    [Fact]
    public void Refund_HoldsTheMaskedCardAndTheRefundReference()
    {
        using var content = Content(
            AuthorizeNetRequests.Refund(Credentials, "2149186960", "1111", Usd, 550, "R0123456789abcdef012"),
            AuthorizeNetRequests.CreateTransactionRequest);

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal("refundTransaction", transaction.GetProperty("transactionType").GetString());
        Assert.Equal("5.50", transaction.GetProperty("amount").GetString());
        Assert.Equal("2149186960", transaction.GetProperty("refTransId").GetString());
        Assert.Equal(
            "R0123456789abcdef012", transaction.GetProperty("order").GetProperty("invoiceNumber").GetString());
    }

    /// <summary>The void names the transaction and nothing else.</summary>
    [Fact]
    public void Void_HoldsOnlyTheTypeAndTheTransaction()
    {
        using var content = Content(
            AuthorizeNetRequests.Void(Credentials, "2149186960"), AuthorizeNetRequests.CreateTransactionRequest);

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal(new[] { "transactionType", "refTransId" }, NamesOf(transaction));
        Assert.Equal("voidTransaction", transaction.GetProperty("transactionType").GetString());
        Assert.Equal("2149186960", transaction.GetProperty("refTransId").GetString());
    }

    /// <summary>The merchant details request holds only the credentials.</summary>
    [Fact]
    public void MerchantDetails_HoldsOnlyTheCredentials()
    {
        using var content = Content(
            AuthorizeNetRequests.MerchantDetails(Credentials), AuthorizeNetRequests.MerchantDetailsRequest);

        Assert.Equal(new[] { "merchantAuthentication" }, NamesOf(content.RootElement));
    }

    /// <summary>A payment that is to save the card names the customer profile and offers the payer to save it, and
    /// the reference is then no merchant customer id.</summary>
    /// <returns>Nothing.</returns>
    [Fact]
    public void HostedPage_SavingACard_NamesTheCustomerProfile()
    {
        var instruction = Instruction with { SavePaymentMethod = true, CustomerRef = "900100" };

        using var content = HostedPage(instruction);

        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal("900100", transaction.GetProperty("profile").GetProperty("customerProfileId").GetString());
        Assert.False(transaction.TryGetProperty("customer", out _));
        var names = transaction.EnumerateObject().Select(p => p.Name).ToList();
        Assert.True(names.IndexOf("profile") < names.IndexOf("order"));
        var options = SettingsOf(content)["hostedPaymentCustomerOptions"];
        Assert.True(options.GetProperty("addPaymentProfile").GetBoolean());
    }

    /// <summary>A payment that does not save a card, or whose reference is no profile id, sends no profile.</summary>
    /// <param name="save">Whether the payment asks to save the card.</param>
    /// <param name="customerRef">The customer reference.</param>
    [Theory]
    [InlineData(false, "900100")]
    [InlineData(true, "client-42")]
    [InlineData(true, null)]
    public void HostedPage_NotSavingACard_SendsNoProfile(bool save, string? customerRef)
    {
        var instruction = Instruction with { SavePaymentMethod = save, CustomerRef = customerRef };

        using var content = HostedPage(instruction);

        Assert.False(content.RootElement.GetProperty("transactionRequest").TryGetProperty("profile", out _));
        Assert.False(SettingsOf(content).ContainsKey("hostedPaymentCustomerOptions"));
    }
}
