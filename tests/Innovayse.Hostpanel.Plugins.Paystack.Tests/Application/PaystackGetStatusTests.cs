using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// Reading the state of a payment: what counts as paid, what stays open and what is declined.
/// </summary>
public sealed class PaystackGetStatusTests
{
    /// <summary>
    /// Builds a harness whose verify route answers once.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="body">The body of the answer.</param>
    /// <param name="overrides">Settings to replace.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessAnswering(
        HttpStatusCode status, string body, IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var harness = new GatewayHarness(overrides);
        harness.Handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, status, body);
        return harness;
    }

    /// <summary>
    /// A successful transaction is paid, with the reference, the amount in minor units and the numeric currency the
    /// host compares with the invoice, and nothing is logged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_SuccessfulTransaction_ReportsPaidWithAmountAndCurrency()
    {
        var harness = HarnessAnswering(HttpStatusCode.OK, PaystackSamples.Transaction("success"));

        var result = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(PaystackSamples.Reference, result.TransactionId);
        Assert.Equal(1050000L, result.AmountMinor);
        Assert.Equal("566", result.Currency);
        Assert.Equal("Success", result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// The amount is reported to the minor unit without any scaling, in whichever supported currency is configured.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ConfiguredCurrencyUsd_ReportsTheAmountAsIsWithItsNumericCode()
    {
        var harness = HarnessAnswering(
            HttpStatusCode.OK,
            PaystackSamples.Transaction("success", "1050", "USD"),
            new Dictionary<string, string?> { [PaystackConfigKeys.Currency] = "USD" });

        var result = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, result.State);
        Assert.Equal(1050L, result.AmountMinor);
        Assert.Equal("840", result.Currency);
    }

    /// <summary>
    /// Every status that is not exactly <c>success</c>, a failed or abandoned attempt included, is pending and never
    /// carries a reference or an amount. A word that only looks like <c>success</c>, or that Paystack adds later, is
    /// never paid. The raw status the host gets is the name of the status the plugin read, never Paystack's text.
    /// </summary>
    /// <param name="status">The Paystack status word.</param>
    /// <param name="raw">The raw status the host is given.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", nameof(PaystackTransactionStatus.Failed))]
    [InlineData("abandoned", nameof(PaystackTransactionStatus.Abandoned))]
    [InlineData("ongoing", nameof(PaystackTransactionStatus.Ongoing))]
    [InlineData("pending", nameof(PaystackTransactionStatus.Pending))]
    [InlineData("processing", nameof(PaystackTransactionStatus.Processing))]
    [InlineData("queued", nameof(PaystackTransactionStatus.Queued))]
    [InlineData("reversed", nameof(PaystackTransactionStatus.Reversed))]
    [InlineData("something_new", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData("SUCCESS", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData("Success", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData(" success", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData("s_u_c_c_e_s_s", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData("suc-cess", nameof(PaystackTransactionStatus.Unknown))]
    [InlineData("<script>alert(1)</script>", nameof(PaystackTransactionStatus.Unknown))]
    public async Task GetStatusAsync_StatusOtherThanSuccess_ReportsPending(string status, string raw)
    {
        var harness = HarnessAnswering(HttpStatusCode.OK, PaystackSamples.Transaction(status));

        var result = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Equal(raw, result.RawStatus);
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A successful transaction whose answer carries no reference, another reference, no currency, another currency, or
    /// no usable amount (missing, zero, negative, fractional or too large for the host) is never paid: it stays pending
    /// and a warning is logged, because a payment must not be credited without a known amount.
    /// </summary>
    /// <param name="amount">The amount in the answer as JSON number text, or <see langword="null"/> for none.</param>
    /// <param name="currency">The currency in the answer, or <see langword="null"/> for none.</param>
    /// <param name="reference">The reference in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("1050000", null, PaystackSamples.Reference)]
    [InlineData("1050000", "XYZ", PaystackSamples.Reference)]
    [InlineData("1050000", "USD", PaystackSamples.Reference)]
    [InlineData("1050000", "ngn", PaystackSamples.Reference)]
    [InlineData("1050000", "Ngn", PaystackSamples.Reference)]
    [InlineData("1050000", " NGN", PaystackSamples.Reference)]
    [InlineData(null, "NGN", PaystackSamples.Reference)]
    [InlineData("0", "NGN", PaystackSamples.Reference)]
    [InlineData("-5", "NGN", PaystackSamples.Reference)]
    [InlineData("1050.5", "NGN", PaystackSamples.Reference)]
    [InlineData("100000000000000000000", "NGN", PaystackSamples.Reference)]
    [InlineData("1050000", "NGN", null)]
    [InlineData("1050000", "NGN", "ref_other")]
    public async Task GetStatusAsync_SuccessWithUnusableAnswer_StaysPendingAndWarns(
        string? amount, string? currency, string? reference)
    {
        var harness = HarnessAnswering(
            HttpStatusCode.OK, PaystackSamples.Transaction("success", amount, currency, reference));

        var result = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
        Assert.Null(result.Currency);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            "Paystack reports transaction INV-1001 as successful, but the answer does not match the request "
            + "or carries no usable amount or currency, so it is kept pending",
            warning.Message);
    }

    /// <summary>
    /// A reference Paystack does not know is declined, like a session that never completed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_UnknownReference_ReportsDeclined()
    {
        var harness = HarnessAnswering(HttpStatusCode.NotFound, PaystackSamples.Error("transaction_not_found"));

        var result = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
        Assert.Null(result.TransactionId);
        Assert.Null(result.AmountMinor);
    }

    /// <summary>
    /// Only an unknown transaction is declined: any other refusal or outage is raised, so the host asks again instead
    /// of reading it as a decline, and the kind tells it whether asking again can help.
    /// </summary>
    /// <param name="status">The HTTP status Paystack answers.</param>
    /// <param name="kind">The name of the kind of failure raised.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.Forbidden, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(PaystackFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(PaystackFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(PaystackFailureKind.ServerError))]
    public async Task GetStatusAsync_RefusalOrOutage_Throws(HttpStatusCode status, string kind)
    {
        var harness = HarnessAnswering(status, PaystackSamples.Error("invalid_Key"));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(kind, ex.Kind.ToString());
        Assert.Contains($"HTTP {(int)status}", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A broken connection is raised as a transport failure, never read as a decline.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_ConnectionBreaks_ThrowsATransportFailure()
    {
        var harness = new GatewayHarness();
        harness.Handler.Fail(HttpMethod.Get, PaystackSamples.VerifyPath, new HttpRequestException("connection reset"));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Transport, ex.Kind);
    }

    /// <summary>
    /// A success answer that does not say it worked, or whose amount is not a number, is raised as unreadable and is
    /// never read as a payment.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(
        "{\"status\":false,\"data\":{\"status\":\"success\",\"reference\":\"" + PaystackSamples.Reference + "\"}}")]
    [InlineData("{\"status\":true,\"data\":{\"status\":\"success\",\"amount\":\"1050000\",\"currency\":\"NGN\"}}")]
    [InlineData("{\"status\":true}")]
    public async Task GetStatusAsync_UnreadableAnswer_Throws(string body)
    {
        var harness = HarnessAnswering(HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>
    /// A blank reference is refused before Paystack is called.
    /// </summary>
    /// <param name="reference">The reference.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task GetStatusAsync_BlankReference_ThrowsBeforeAnyCall(string reference)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.GetStatusAsync(reference, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }
}
