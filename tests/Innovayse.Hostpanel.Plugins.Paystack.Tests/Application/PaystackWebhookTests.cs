using System.Net;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Paystack.Application;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// The webhook: a signed <c>charge.success</c> only asks the host to read the order, and nothing else ever does, so a
/// delivery can never settle a payment.
/// </summary>
public sealed class PaystackWebhookTests
{
    /// <summary>
    /// Reads the text of a raw reply.
    /// </summary>
    /// <param name="reply">The reply.</param>
    /// <returns>The body as text.</returns>
    private static string TextOf(PluginReply reply)
    {
        return Encoding.UTF8.GetString(reply.RawBody.Span);
    }

    /// <summary>
    /// Delivers a body signed with the key of the harness, as the host would.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="body">The request body.</param>
    /// <param name="host">The host facts of the call.</param>
    /// <returns>The reply.</returns>
    private static Task<PluginReply> DeliverAsync(GatewayHarness harness, string body, IPluginHostApi host)
    {
        var call = PaystackWebhookSamples.Delivery(body, PaystackWebhookSamples.Sign(body), host);
        return harness.Gateway.HandleAsync(call, CancellationToken.None);
    }

    /// <summary>
    /// A signed charge success asks the host to read the order once, with the reference, and is acknowledged with a
    /// plain 200 and nothing logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedChargeSuccess_AsksTheHostToReadTheOrderOnce()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, PaystackWebhookSamples.Body(), host);

        Assert.Equal(PluginReplyKind.Raw, reply.Kind);
        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Equal("text/plain; charset=utf-8", reply.ContentType);
        Assert.Equal(new[] { PaystackSamples.Reference }, host.Requested);
        Assert.Empty(harness.Handler.Requests);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A missing signature, one made with another key, one of another body and one sent twice are refused with a plain
    /// answer that reveals nothing, and the host is never asked to read anything.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_AnUnsignedOrBadlySignedRequest_IsRefusedAndAsksNothing()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var body = PaystackWebhookSamples.Body();
        var signature = PaystackWebhookSamples.Sign(body);
        var twice = PaystackWebhookSamples.Delivery(body, signature, host);
        var sentTwice = new PluginCall
        {
            Area = twice.Area,
            Method = twice.Method,
            Route = twice.Route,
            Language = twice.Language,
            Caller = twice.Caller,
            Host = twice.Host,
            Store = twice.Store,
            Headers = new Dictionary<string, IReadOnlyList<string>>
            {
                [PaystackWebhookSamples.SignatureHeader] = [signature, signature],
            },
            Body = twice.Body,
            ContentType = twice.ContentType,
        };
        var calls = new[]
        {
            PaystackWebhookSamples.Delivery(body, null, host),
            PaystackWebhookSamples.Delivery(body, PaystackWebhookSamples.Sign(body, "sk_test_other"), host),
            PaystackWebhookSamples.Delivery(body, PaystackWebhookSamples.Sign(body + " "), host),
            PaystackWebhookSamples.Delivery(body, signature.ToUpperInvariant(), host),
            sentTwice,
        };

        foreach (var call in calls)
        {
            var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

            Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
            Assert.Equal("Invalid webhook", TextOf(reply));
        }

        Assert.Empty(host.Requested);
        Assert.All(harness.Logger.Entries, entry => Assert.Equal(LogLevel.Warning, entry.Level));
        Assert.DoesNotContain(
            harness.Logger.Entries, entry => entry.Message.Contains(GatewayHarness.ApiKey, StringComparison.Ordinal));
    }

    /// <summary>
    /// A plugin with no secret key can verify nothing, so it refuses every delivery.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_NoSecretKey_RefusesEveryDelivery()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.ApiKey] = null });
        var host = new RecordingPaymentHost();
        var body = PaystackWebhookSamples.Body();
        var call = PaystackWebhookSamples.Delivery(body, PaystackWebhookSamples.Sign(body, string.Empty), host);

        var reply = await harness.Gateway.HandleAsync(call, CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A signed event the plugin does not act on, and a signed charge success that names no reference or a reference no
    /// payment of this plugin could have, is acknowledged and asks the host nothing.
    /// </summary>
    /// <param name="body">The signed body.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("{\"event\":\"charge.dispute.create\",\"data\":{\"reference\":\"INV-1001\"}}")]
    [InlineData("{\"event\":\"refund.processed\",\"data\":{\"reference\":\"INV-1001\"}}")]
    [InlineData("{\"event\":\"refund.processed\",\"data\":{\"transaction_reference\":\"INV 1001\"}}")]
    [InlineData("{\"event\":\"charge.success\",\"data\":{}}")]
    [InlineData("{\"event\":\"charge.success\",\"data\":{\"reference\":\"INV 1001\"}}")]
    [InlineData("{\"event\":\"charge.success\",\"data\":{\"reference\":\"\"}}")]
    public async Task HandleAsync_SignedEventNotActedOn_IsAcknowledgedAndAsksNothing(string body)
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, body, host);

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A signed body that is not an event is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_SignedBodyThatIsNotAnEvent_IsRefused()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();

        var reply = await DeliverAsync(harness, "not json", host);

        Assert.Equal((int)HttpStatusCode.BadRequest, reply.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A host without the payment capability still gets a plain acknowledgement, because the host reads pending orders
    /// on its own schedule.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_HostWithoutThePaymentCapability_StillGetsAnAcknowledgement()
    {
        var harness = new GatewayHarness();

        var reply = await DeliverAsync(harness, PaystackWebhookSamples.Body(), new PlainPluginHost());

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal("ok", TextOf(reply));
    }

    /// <summary>
    /// A body over the bound is refused before it is hashed, and a call that is not the declared callback route is a
    /// problem, not a delivery.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task HandleAsync_OversizedBodyOrAnotherRoute_IsNotAccepted()
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var oversized = new string('a', PaystackWebhookEndpoint.MaxBodyBytes + 1);
        var tooBig = PaystackWebhookSamples.Delivery(oversized, PaystackWebhookSamples.Sign(oversized), host);
        var body = PaystackWebhookSamples.Body();
        var elsewhere = PaystackWebhookSamples.Delivery(
            body, PaystackWebhookSamples.Sign(body), host, PluginArea.Client, "/other");

        var big = await harness.Gateway.HandleAsync(tooBig, CancellationToken.None);
        var other = await harness.Gateway.HandleAsync(elsewhere, CancellationToken.None);

        Assert.Equal((int)HttpStatusCode.BadRequest, big.Status);
        Assert.Equal(PluginReplyKind.Problem, other.Kind);
        Assert.Equal((int)HttpStatusCode.NotFound, other.Status);
        Assert.Empty(host.Requested);
    }

    /// <summary>
    /// A signed refund event asks the host to read the order the refund belongs to, named by the transaction reference
    /// of the event, so the host learns where the refund stands sooner.
    /// </summary>
    /// <param name="name">The refund event.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("refund.pending")]
    [InlineData("refund.processing")]
    [InlineData("refund.processed")]
    [InlineData("refund.failed")]
    public async Task HandleAsync_SignedRefundEvent_AsksTheHostToReadTheOrderOfTheTransaction(string name)
    {
        var harness = new GatewayHarness();
        var host = new RecordingPaymentHost();
        var body = "{\"event\":\"" + name + "\",\"data\":{\"status\":\"processed\",\"transaction_reference\":\""
            + PaystackSamples.Reference + "\",\"refund_reference\":\"r-1\"}}";

        var reply = await DeliverAsync(harness, body, host);

        Assert.Equal((int)HttpStatusCode.OK, reply.Status);
        Assert.Equal(new[] { PaystackSamples.Reference }, host.Requested);
        Assert.Empty(harness.Handler.Requests);
    }
}
