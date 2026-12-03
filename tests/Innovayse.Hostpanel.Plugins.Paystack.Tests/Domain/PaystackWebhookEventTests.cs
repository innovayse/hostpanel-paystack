using System.Text;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// Reading a webhook delivery: what it announces and which transaction it names.
/// </summary>
public sealed class PaystackWebhookEventTests
{
    /// <summary>
    /// Reads a body given as text.
    /// </summary>
    /// <param name="text">The body text.</param>
    /// <returns>The event, or <see langword="null"/>.</returns>
    private static PaystackWebhookEvent? Read(string text)
    {
        return PaystackWebhookEvent.Read(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>
    /// A successful charge reads as that kind and names its reference.
    /// </summary>
    [Fact]
    public void Read_ChargeSuccess_NamesTheKindAndTheReference()
    {
        var delivery = Read(PaystackWebhookSamples.Body());

        Assert.Equal(
            new PaystackWebhookEvent(PaystackWebhookEventKind.ChargeSuccess, PaystackSamples.Reference), delivery);
    }

    /// <summary>
    /// An event the plugin does not know reads as another kind, however it is written.
    /// </summary>
    /// <param name="name">The event name.</param>
    [Theory]
    [InlineData("charge.dispute.create")]
    [InlineData("CHARGE.SUCCESS")]
    [InlineData("charge.success ")]
    [InlineData("")]
    public void Read_AnotherEvent_IsOfAnotherKind(string name)
    {
        var delivery = Read(PaystackWebhookSamples.Body(name));

        Assert.Equal(PaystackWebhookEventKind.Other, delivery?.Kind);
    }

    /// <summary>
    /// A body without a reference, with a reference that is not text, or without a data object names no transaction.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("{\"event\":\"charge.success\",\"data\":{}}")]
    [InlineData("{\"event\":\"charge.success\",\"data\":{\"reference\":5}}")]
    [InlineData("{\"event\":\"charge.success\",\"data\":\"x\"}")]
    [InlineData("{\"event\":\"charge.success\"}")]
    public void Read_NoReadableReference_NamesNoTransaction(string body)
    {
        var delivery = Read(body);

        Assert.Equal(PaystackWebhookEventKind.ChargeSuccess, delivery?.Kind);
        Assert.Null(delivery?.Reference);
    }

    /// <summary>
    /// A body that is not a JSON object is not an event.
    /// </summary>
    /// <param name="body">The body.</param>
    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("[1,2]")]
    [InlineData("\"charge.success\"")]
    public void Read_NotAnObject_IsNotAnEvent(string body)
    {
        Assert.Null(Read(body));
    }

    /// <summary>
    /// A refund event names the transaction it belongs to by the transaction reference, not by a reference of its own.
    /// </summary>
    /// <param name="name">The refund event.</param>
    [Theory]
    [InlineData("refund.pending")]
    [InlineData("refund.processed")]
    [InlineData("refund.failed")]
    public void Read_RefundEvent_NamesTheKindAndTheTransactionReference(string name)
    {
        var body = "{\"event\":\"" + name + "\",\"data\":{\"reference\":\"ignored\",\"transaction_reference\":\""
            + PaystackSamples.Reference + "\"}}";

        var delivery = Read(body);

        Assert.Equal(
            new PaystackWebhookEvent(PaystackWebhookEventKind.RefundChanged, PaystackSamples.Reference), delivery);
    }
}
