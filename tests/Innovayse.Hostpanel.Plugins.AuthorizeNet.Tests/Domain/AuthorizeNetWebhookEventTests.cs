using System.Text;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Domain.Enums;
using Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Domain;

/// <summary>Reading a webhook delivery: what it announces and which transaction it names.</summary>
public sealed class AuthorizeNetWebhookEventTests
{
    /// <summary>Reads a body given as text.</summary>
    /// <param name="body">The body.</param>
    /// <returns>The event, or <see langword="null"/>.</returns>
    private static AuthorizeNetWebhookEvent? Read(string body)
    {
        return AuthorizeNetWebhookEvent.Read(Encoding.UTF8.GetBytes(body));
    }

    /// <summary>A payment notification names its transaction, whether the id is written as text or as a
    /// number.</summary>
    /// <param name="id">The JSON text of the id member.</param>
    [Theory]
    [InlineData("\"2149186960\"")]
    [InlineData("2149186960")]
    public void Read_APaymentNotification_NamesTheTransaction(string id)
    {
        var delivery = Read(AuthorizeNetWebhookSamples.Body(id: id));

        Assert.Equal(AuthorizeNetWebhookEventKind.Payment, delivery?.Kind);
        Assert.Equal(AuthorizeNetSamples.TransactionId, delivery?.TransactionId);
    }

    /// <summary>A payment notification whose id is not a transaction id names none.</summary>
    /// <param name="id">The JSON text of the id member.</param>
    [Theory]
    [InlineData("\"abc\"")]
    [InlineData("\"0\"")]
    [InlineData("\"\"")]
    [InlineData("null")]
    [InlineData("{}")]
    public void Read_APaymentNotificationWithAnUnusableId_NamesNothing(string id)
    {
        var delivery = Read(AuthorizeNetWebhookSamples.Body(id: id));

        Assert.Equal(AuthorizeNetWebhookEventKind.Payment, delivery?.Kind);
        Assert.Null(delivery?.TransactionId);
    }

    /// <summary>An event that is not about a payment transaction is another kind and names nothing.</summary>
    /// <param name="eventType">The event type.</param>
    /// <param name="entityName">The entity of the payload.</param>
    [Theory]
    [InlineData("net.authorize.customer.created", "transaction")]
    [InlineData("net.authorize.payment.authcapture.created", "customerProfile")]
    [InlineData("", "transaction")]
    public void Read_AnotherEvent_IsOther(string eventType, string entityName)
    {
        var delivery = Read(AuthorizeNetWebhookSamples.Body(eventType, entityName: entityName));

        Assert.Equal(AuthorizeNetWebhookEventKind.Other, delivery?.Kind);
        Assert.Null(delivery?.TransactionId);
    }

    /// <summary>A body that is not a JSON object is not an event.</summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    public void Read_ABodyThatIsNotAnObject_IsNull(string body)
    {
        Assert.Null(Read(body));
    }
}
