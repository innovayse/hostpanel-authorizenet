using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Infrastructure;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Application;

/// <summary>Cards kept in a customer profile: finding the customer, listing, defaulting and removing cards, and
/// charging one without the payer present.</summary>
public sealed class AuthorizeNetStoredCardTests
{
    /// <summary>A charge of 10.50 USD (numeric code 840) on the sample card.</summary>
    private static readonly StoredChargeInstruction Charge = new(
        AuthorizeNetSamples.CustomerProfileId,
        AuthorizeNetSamples.PaymentProfileId,
        1050,
        "840",
        "INV-12",
        "attempt-1",
        null);

    /// <summary>The customer is created from the client reference, and the answer is the profile id.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_CreatesTheProfile()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.CreateCustomerProfileRequest, AuthorizeNetSamples.CustomerProfileCreated());

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client42", "payer@example.test", null), CancellationToken.None);

        Assert.Equal(AuthorizeNetSamples.CustomerProfileId, result.CustomerRef);
        using var content = harness.Handler.Requests.Single().Content();
        var profile = content.RootElement.GetProperty("createCustomerProfileRequest").GetProperty("profile");
        Assert.Equal("client42", profile.GetProperty("merchantCustomerId").GetString());
        Assert.Equal("payer@example.test", profile.GetProperty("email").GetString());
    }

    /// <summary>A client that has a profile already is answered with that profile, so the call is safe to
    /// repeat.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_ClientWithAProfile_AnswersTheExistingOne()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.CreateCustomerProfileRequest, AuthorizeNetSamples.CustomerProfileDuplicate("777"));

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client42", null, null), CancellationToken.None);

        Assert.Equal("777", result.CustomerRef);
    }

    /// <summary>A card is listed with its brand and last four digits, and no expiry because Authorize.Net masks
    /// it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_ListsTheCardsOfTheProfile()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.GetCustomerProfileRequest, AuthorizeNetSamples.CustomerProfile());

        var methods = await harness.Gateway.ListMethodsAsync(
            AuthorizeNetSamples.CustomerProfileId, CancellationToken.None);

        var method = Assert.Single(methods);
        Assert.Equal(AuthorizeNetSamples.PaymentProfileId, method.MethodRef);
        Assert.Equal("Visa", method.Brand);
        Assert.Equal("1111", method.Last4);
        Assert.True(method.IsDefault);
        Assert.False(method.HasExpiry);
    }

    /// <summary>A profile Authorize.Net does not know holds no cards.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_UnknownProfile_ListsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.GetCustomerProfileRequest, AuthorizeNetSamples.Error("E00040"));

        var methods = await harness.Gateway.ListMethodsAsync(
            AuthorizeNetSamples.CustomerProfileId, CancellationToken.None);

        Assert.Empty(methods);
    }

    /// <summary>A reference that is not a profile id is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_ReferenceThatIsNotAnId_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.ListMethodsAsync("../1", CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>Making a card the default sends the card masked, never a card number.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethodAsync_SendsTheCardMasked()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            AuthorizeNetRequests.GetCustomerProfileRequest, AuthorizeNetSamples.CustomerProfile(false));
        harness.Handler.Reply(AuthorizeNetRequests.UpdatePaymentProfileRequest, AuthorizeNetSamples.Done());

        await harness.Gateway.SetDefaultMethodAsync(
            AuthorizeNetSamples.CustomerProfileId, AuthorizeNetSamples.PaymentProfileId, CancellationToken.None);

        using var content = harness.Handler.Requests.Last().Content();
        var profile = content.RootElement
            .GetProperty("updateCustomerPaymentProfileRequest")
            .GetProperty("paymentProfile");
        Assert.True(profile.GetProperty("defaultPaymentProfile").GetBoolean());
        var card = profile.GetProperty("payment").GetProperty("creditCard");
        Assert.Equal("XXXX1111", card.GetProperty("cardNumber").GetString());
        Assert.Equal("XXXX", card.GetProperty("expirationDate").GetString());
    }

    /// <summary>Making a card the default that the customer does not hold is refused and changes nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethodAsync_CardTheCustomerDoesNotHold_IsRefused()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.GetCustomerProfileRequest, AuthorizeNetSamples.CustomerProfile());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.SetDefaultMethodAsync(
                AuthorizeNetSamples.CustomerProfileId, "123", CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.UpdatePaymentProfileRequest));
    }

    /// <summary>Removing a card deletes its payment profile, and removing one that is gone already is not a
    /// failure.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_DeletesTheCardAndToleratesAGoneOne()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.DeletePaymentProfileRequest, AuthorizeNetSamples.Done());
        harness.Handler.Reply(AuthorizeNetRequests.DeletePaymentProfileRequest, AuthorizeNetSamples.Error("E00040"));

        await harness.Gateway.RemoveMethodAsync(
            AuthorizeNetSamples.CustomerProfileId, AuthorizeNetSamples.PaymentProfileId, CancellationToken.None);
        await harness.Gateway.RemoveMethodAsync(
            AuthorizeNetSamples.CustomerProfileId, AuthorizeNetSamples.PaymentProfileId, CancellationToken.None);

        Assert.Equal(2, harness.Handler.Count(AuthorizeNetRequests.DeletePaymentProfileRequest));
    }

    /// <summary>A charge is made with the profile, is flagged as a charge the merchant starts, and is stamped with a
    /// reference made from the idempotency key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_ChargesTheProfileAsASubsequentAuthorization()
    {
        var harness = ChargeHarness();
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.Charge("1"));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal(AuthorizeNetSamples.TransactionId, result.TransactionId);
        Assert.Equal(1050, result.AmountMinor);
        Assert.Equal("840", result.Currency);
        using var content = harness.Handler.Requests.Single(
            r => r.Root == AuthorizeNetRequests.CreateTransactionRequest).Content();
        var transaction = content.RootElement.GetProperty("transactionRequest");
        Assert.Equal("10.50", transaction.GetProperty("amount").GetString());
        var profile = transaction.GetProperty("profile");
        Assert.Equal(AuthorizeNetSamples.CustomerProfileId, profile.GetProperty("customerProfileId").GetString());
        Assert.Equal(
            AuthorizeNetSamples.PaymentProfileId,
            profile.GetProperty("paymentProfile").GetProperty("paymentProfileId").GetString());
        Assert.Equal("true", transaction.GetProperty("processingOptions").GetProperty("isSubsequentAuth").GetString());
        Assert.Equal(
            AuthorizeNetReferences.ForCharge("attempt-1"),
            transaction.GetProperty("order").GetProperty("invoiceNumber").GetString());
    }

    /// <summary>A declined charge is a declined outcome, and one held for review is pending.</summary>
    /// <param name="responseCode">The response code Authorize.Net answers.</param>
    /// <param name="expected">The outcome the host gets.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("2", StoredChargeOutcome.Declined)]
    [InlineData("4", StoredChargeOutcome.Pending)]
    public async Task ChargeAsync_DeclinedOrHeld_IsNeverSucceeded(string responseCode, StoredChargeOutcome expected)
    {
        var harness = ChargeHarness();
        harness.Handler.Reply(AuthorizeNetRequests.CreateTransactionRequest, AuthorizeNetSamples.Charge(responseCode));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.AmountMinor);
    }

    /// <summary>A retry whose charge went through is answered from the transaction under the key's reference and sends
    /// nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_RetryOfAChargeThatWentThrough_SendsNothing()
    {
        var harness = new GatewayHarness();
        var reference = AuthorizeNetReferences.ForCharge("attempt-1");
        harness.Handler.Reply(
            AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1, AuthorizeNetSamples.Line("capturedPendingSettlement", reference)));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        harness.Handler.Reply(
            AuthorizeNetRequests.TransactionDetailsRequest,
            AuthorizeNetSamples.Details("capturedPendingSettlement", invoiceNumber: reference));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal(0, harness.Handler.Count(AuthorizeNetRequests.CreateTransactionRequest));
    }

    /// <summary>A charge in a currency the plugin does not charge in is refused before any call.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_OtherCurrency_IsRefused()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.ChargeAsync(Charge with { Currency = "978" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>A key that charged nothing is not found, and one that did is found with its outcome.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_NotFoundThenFound()
    {
        var harness = new GatewayHarness();
        var reference = AuthorizeNetReferences.ForCharge("attempt-1");
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(
            AuthorizeNetRequests.UnsettledListRequest,
            AuthorizeNetSamples.TransactionList(1, AuthorizeNetSamples.Line("declined", reference)));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());

        var none = await harness.Gateway.FindChargeAsync(
            AuthorizeNetSamples.CustomerProfileId, "attempt-1", CancellationToken.None);
        var declined = await harness.Gateway.FindChargeAsync(
            AuthorizeNetSamples.CustomerProfileId, "attempt-1", CancellationToken.None);

        Assert.False(none.Found);
        Assert.True(declined.Found);
        Assert.Equal(StoredChargeOutcome.Declined, declined.Outcome);
    }

    /// <summary>A card cannot be added on its own yet, and a session id is an abandoned one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethodAsync_IsNotSupported_AndCompleteSaysNothingWasSaved()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<NotSupportedException>(() => harness.Gateway.BeginSaveMethodAsync(
            new SaveMethodContext(AuthorizeNetSamples.CustomerProfileId, "https://shop.example.test/back"),
            CancellationToken.None));
        var result = await harness.Gateway.CompleteSaveMethodAsync("any", CancellationToken.None);

        Assert.False(result.Saved);
        Assert.Null(result.Method);
    }

    /// <summary>Builds a harness whose transaction lists are empty, so a charge finds no earlier one.</summary>
    /// <returns>The harness.</returns>
    private static GatewayHarness ChargeHarness()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(AuthorizeNetRequests.UnsettledListRequest, AuthorizeNetSamples.TransactionList(0));
        harness.Handler.Reply(AuthorizeNetRequests.SettledBatchListRequest, AuthorizeNetSamples.BatchList());
        return harness;
    }
}
