using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// The return of the payer, and refunds that finish after the call that starts them.
/// </summary>
public sealed class PaystackReturnAndRefundStateTests
{
    /// <summary>
    /// The refund the tests start: 5,000.00 of the sample transaction under the host refund id <c>refund-1</c>.
    /// </summary>
    private static readonly RefundInstruction Refund = new(PaystackSamples.Reference, 500000, "refund-1", 0);

    /// <summary>
    /// A return that names the payment's own reference reads the payment from Paystack, and the answer is Paystack's.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteAsync_ReturnNamesThisPayment_ReadsTheStatus()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));
        var parameters = new Dictionary<string, string>
        {
            ["reference"] = PaystackSamples.Reference,
            ["trxref"] = PaystackSamples.Reference,
        };

        var status = await harness.Gateway.CompleteAsync(PaystackSamples.Reference, parameters, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Get, PaystackSamples.VerifyPath));
    }

    /// <summary>
    /// A return with no parameters still reads the payment, because the status is always Paystack's own answer.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CompleteAsync_NoParameters_StillReadsTheStatus()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("pending"));

        var status = await harness.Gateway.CompleteAsync(
            PaystackSamples.Reference, new Dictionary<string, string>(), CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
    }

    /// <summary>
    /// A return that names another transaction is not read: the payment stays pending, a warning is logged and Paystack
    /// is not called.
    /// </summary>
    /// <param name="name">The parameter that names the other transaction.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("reference")]
    [InlineData("trxref")]
    public async Task CompleteAsync_ReturnNamesAnotherTransaction_StaysPendingAndReadsNothing(string name)
    {
        var harness = new GatewayHarness();
        var parameters = new Dictionary<string, string> { [name] = "INV-9999" };

        var status = await harness.Gateway.CompleteAsync(PaystackSamples.Reference, parameters, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, status.State);
        Assert.Empty(harness.Handler.Requests);
        Assert.Single(harness.Logger.Entries);
    }

    /// <summary>
    /// A refund Paystack has queued is pending until the money has gone back, and one it has processed is completed;
    /// either way the answer carries the Paystack refund id.
    /// </summary>
    /// <param name="word">The status word of the refund Paystack creates.</param>
    /// <param name="expected">The state for the host.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending", PaymentRefundState.Pending)]
    [InlineData("processing", PaymentRefundState.Pending)]
    [InlineData("processed", PaymentRefundState.Completed)]
    public async Task StartRefundAsync_RefundCreated_ReportsWhereItStands(string word, PaymentRefundState expected)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.RefundList(1));
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund(word));

        var result = await harness.Gateway.StartRefundAsync(Refund, CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal(PaystackSamples.RefundId, result.GatewayReference);
    }

    /// <summary>
    /// A retry finds the refund the first call made and answers its state without sending a second one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_RetryOfARefundThatHappened_AnswersItAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.RefundsPath,
            HttpStatusCode.OK,
            PaystackSamples.RefundList(1, PaystackSamples.RefundObject(status: "processed")));

        var result = await harness.Gateway.StartRefundAsync(Refund, CancellationToken.None);

        Assert.Equal(PaymentRefundState.Completed, result.State);
        Assert.Equal(PaystackSamples.RefundId, result.GatewayReference);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>
    /// A refund that was reversed moved no money, so a retry makes a new one instead of answering it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task StartRefundAsync_EarlierRefundWasReversed_MakesANewOne()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.RefundsPath,
            HttpStatusCode.OK,
            PaystackSamples.RefundList(1, PaystackSamples.RefundObject("3000", "reversed")));
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        var result = await harness.Gateway.StartRefundAsync(Refund, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, result.GatewayReference);
        Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>
    /// The state of a started refund follows Paystack's word: processed is completed, failed and reversed moved no money
    /// and are failed, and every other word, needs-attention included, stays pending.
    /// </summary>
    /// <param name="word">The status word of the refund.</param>
    /// <param name="expected">The state for the host.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("processed", PaymentRefundState.Completed)]
    [InlineData("pending", PaymentRefundState.Pending)]
    [InlineData("processing", PaymentRefundState.Pending)]
    [InlineData("needs-attention", PaymentRefundState.Pending)]
    [InlineData("something-new", PaymentRefundState.Pending)]
    [InlineData("failed", PaymentRefundState.Failed)]
    [InlineData("reversed", PaymentRefundState.Failed)]
    public async Task GetRefundStateAsync_StatusWord_DecidesTheState(string word, PaymentRefundState expected)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            "/refund/" + PaystackSamples.RefundId,
            HttpStatusCode.OK,
            PaystackStoredSamples.RefundFetch(PaystackSamples.RefundId, word));

        var result = await harness.Gateway.GetRefundStateAsync(Refund, PaystackSamples.RefundId, CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal(PaystackSamples.RefundId, result.GatewayReference);
    }

    /// <summary>
    /// An answer for another refund, or for a refund of another transaction, is never reported in the name of this one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetRefundStateAsync_AnswerForAnotherRefundOrTransaction_Throws()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            "/refund/" + PaystackSamples.RefundId,
            HttpStatusCode.OK,
            PaystackStoredSamples.RefundFetch("9999", "processed"));
        var other = new GatewayHarness();
        other.Handler.Reply(
            HttpMethod.Get,
            "/refund/" + PaystackSamples.RefundId,
            HttpStatusCode.OK,
            PaystackStoredSamples.RefundFetch(PaystackSamples.RefundId, "processed", "INV-9999"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetRefundStateAsync(Refund, PaystackSamples.RefundId, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => other.Gateway.GetRefundStateAsync(Refund, PaystackSamples.RefundId, CancellationToken.None));
    }

    /// <summary>
    /// A gateway reference that is not a refund id is refused before any call, so it can never change the path.
    /// </summary>
    /// <param name="reference">The gateway reference.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("12a")]
    [InlineData("../transaction")]
    public async Task GetRefundStateAsync_ReferenceIsNotARefundId_ThrowsBeforeAnyCall(string reference)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.GetRefundStateAsync(Refund, reference, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
