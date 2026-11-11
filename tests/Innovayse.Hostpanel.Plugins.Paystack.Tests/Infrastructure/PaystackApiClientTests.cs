using System.Net;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, paths and what failures reveal.
/// </summary>
public sealed class PaystackApiClientTests
{
    /// <summary>
    /// Builds a client against a fake Paystack.
    /// </summary>
    /// <param name="handler">The fake Paystack.</param>
    /// <returns>The client.</returns>
    private static PaystackApiClient CreateClient(FakeHttpMessageHandler handler)
    {
        return new PaystackApiClient(
            new HttpClient(handler), new PaystackClientOptions(GatewayHarness.ApiKey), NullLogger.Instance);
    }

    /// <summary>
    /// A call carries the secret key as a bearer token to Paystack's host and reads the transaction it gets back.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_Request_IsAuthenticatedWithTheKeyAndReadsTheTransaction()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));

        var transaction = await CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None);

        var sent = Assert.Single(handler.Requests);
        Assert.Equal("api.paystack.co", sent.Host);
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
        Assert.Equal(PaystackSamples.Reference, transaction.Reference);
        Assert.Equal("success", transaction.Status);
        Assert.Equal("NGN", transaction.Currency);
        Assert.Equal(1050000m, transaction.Amount);
    }

    /// <summary>
    /// A reference with path or query characters is escaped and cannot change the path or the query it is put in.
    /// </summary>
    [Fact]
    public void Endpoints_ReferenceWithSpecialCharacters_IsEscapedInThePathAndTheQuery()
    {
        Assert.Equal("/transaction/verify/ref%2F..%2Frefund", PaystackEndpoints.Verify("ref/../refund"));
        Assert.Equal("/refund?reference=ref%26perPage%3D1&perPage=100", PaystackEndpoints.RefundsOf("ref&perPage=1"));
    }

    /// <summary>
    /// A failure carries the status and the error code, and neither the key nor Paystack's free text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_Refused_ReportsTheStatusAndCodeWithoutTheKeyOrTheMessage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.Forbidden, PaystackSamples.Error("invalid_Key"));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal(403, ex.HttpStatus);
        Assert.Equal("invalid_Key", ex.ErrorCode);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-MESSAGE", ex.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A call that times out, with the caller not cancelling, fails as a transport failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_TimesOut_ThrowsATransportFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(HttpMethod.Get, PaystackSamples.VerifyPath, new TaskCanceledException());

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Transport, ex.Kind);
        Assert.Equal(0, ex.HttpStatus);
    }

    /// <summary>
    /// A broken connection fails as a transport failure and the message does not carry the key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_ConnectionBreaks_ThrowsATransportFailureWithoutTheKey()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            new HttpRequestException("connection reset, key " + GatewayHarness.ApiKey));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Transport, ex.Kind);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A cancellation the caller asked for stays a cancellation and is not turned into a transport failure.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_CallerCancels_StaysACancellation()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, cancelled.Token));
    }

    /// <summary>
    /// An unknown transaction is told apart from other refusals by its kind.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_Answer404_ThrowsANotFoundFailure()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.NotFound, PaystackSamples.Error(
                "transaction_not_found"));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.NotFound, ex.Kind);
        Assert.Equal(404, ex.HttpStatus);
    }

    /// <summary>
    /// An error page that is not JSON still fails with the status.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_ErrorPageThatIsNotJson_ReportsTheStatusOnly()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(502, ex.HttpStatus);
        Assert.Null(ex.ErrorCode);
    }

    /// <summary>
    /// A success answer that is not JSON, says it did not work, or has no data is a failure of the call.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("{\"status\":true}")]
    [InlineData("{\"status\":false,\"data\":{\"status\":\"success\"}}")]
    [InlineData("{\"data\":{\"status\":\"success\"}}")]
    public async Task VerifyAsync_UnreadableSuccessBody_ThrowsAnUnreadableAnswerFailure(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>
    /// The refund list is read in order, a numeric id also when it is written as text.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListRefundsAsync_Answer_ReadsTheRefundsInOrder()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            PaystackSamples.RefundsPath,
            HttpStatusCode.OK,
            PaystackSamples.RefundList(
                1,
                PaystackSamples.RefundObject("11", "processed", "first"),
                PaystackSamples.RefundObject("\"12\"", "failed", "second")));

        var list = await CreateClient(handler).ListRefundsAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(new[] { "11", "12" }, list.Select(r => r.Id).ToArray());
        Assert.Equal(new[] { "processed", "failed" }, list.Select(r => r.Status).ToArray());
        Assert.Equal(new[] { "first", "second" }, list.Select(r => r.MerchantNote).ToArray());
    }

    /// <summary>
    /// The client options describe themselves without the key, so a log line cannot leak it.
    /// </summary>
    [Fact]
    public void ClientOptions_ToString_HidesTheKey()
    {
        var text = new PaystackClientOptions("super-secret").ToString();

        Assert.DoesNotContain("super-secret", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// The options refuse an empty key.
    /// </summary>
    [Fact]
    public void ClientOptions_EmptyKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => new PaystackClientOptions(" "));
    }
}
