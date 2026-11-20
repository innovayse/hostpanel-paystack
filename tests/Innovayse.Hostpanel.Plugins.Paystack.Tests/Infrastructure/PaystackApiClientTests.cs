using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Infrastructure;

/// <summary>
/// The low-level client: authentication, paths, the limits on an answer and what failures reveal.
/// </summary>
public sealed class PaystackApiClientTests
{
    /// <summary>
    /// The start of a successful verify answer whose padding member brings it to a chosen size.
    /// </summary>
    private const string PaddedPrefix =
        "{\"status\":true,\"data\":{\"reference\":\"" + PaystackSamples.Reference
        + "\",\"status\":\"success\",\"pad\":\"";

    /// <summary>
    /// The end of the padded verify answer.
    /// </summary>
    private const string PaddedSuffix = "\"}}";

    /// <summary>
    /// Builds a client against a fake Paystack.
    /// </summary>
    /// <param name="handler">The fake Paystack.</param>
    /// <param name="logger">The logger the client writes to; a fresh one when <see langword="null"/>.</param>
    /// <param name="time">
    /// The clock the client times its calls on; the system clock when <see langword="null"/>.
    /// </param>
    /// <returns>The client.</returns>
    private static PaystackApiClient CreateClient(
        HttpMessageHandler handler, ILogger? logger = null, TimeProvider? time = null)
    {
        return new PaystackApiClient(
            new HttpClient(handler),
            new PaystackClientOptions(GatewayHarness.ApiKey),
            logger ?? new CapturingLogger<PaystackApiClientTests>(),
            new PluginHttp(time ?? TimeProvider.System));
    }

    /// <summary>
    /// Builds a successful verify answer of an exact size in bytes.
    /// </summary>
    /// <param name="size">The size of the whole answer.</param>
    /// <returns>The JSON text, ASCII only so characters and bytes are the same.</returns>
    private static string PaddedTransaction(int size)
    {
        return PaddedPrefix + new string('a', size - PaddedPrefix.Length - PaddedSuffix.Length) + PaddedSuffix;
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
        Assert.Equal(PaystackTransactionStatus.Success, transaction.Status);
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
    /// A refusal names the status and the error code in its message, and neither the key nor Paystack's free text,
    /// whether in the exception or in the warning the client logs.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_Refused_ReportsTheStatusAndCodeWithoutTheKeyOrTheMessage()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.Forbidden, PaystackSamples.Error("invalid_Key"));
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal("Paystack verify transaction failed: HTTP 403 invalid_Key.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-MESSAGE", ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Paystack verify transaction answered HTTP 403 invalid_Key", warning.Message);
    }

    /// <summary>
    /// Each failure status becomes the kind that tells the caller whether asking again can help: an unknown resource, a
    /// rate limit, a server failure, or any other refusal.
    /// </summary>
    /// <param name="status">The HTTP status Paystack answers.</param>
    /// <param name="kind">The name of the kind the client reports.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.Unauthorized, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.Forbidden, nameof(PaystackFailureKind.Refused))]
    [InlineData(HttpStatusCode.NotFound, nameof(PaystackFailureKind.NotFound))]
    [InlineData(HttpStatusCode.TooManyRequests, nameof(PaystackFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, nameof(PaystackFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, nameof(PaystackFailureKind.ServerError))]
    [InlineData(HttpStatusCode.ServiceUnavailable, nameof(PaystackFailureKind.ServerError))]
    public async Task VerifyAsync_FailureStatus_ReportsTheKindThatTellsWhetherToAskAgain(
        HttpStatusCode status, string kind)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, status, PaystackSamples.Error("some_code"));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(kind, ex.Kind.ToString());
        Assert.Contains($"HTTP {(int)status}", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An error page that is not JSON still fails with the status, and no code.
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

        Assert.Equal("Paystack verify transaction failed: HTTP 502.", ex.Message);
    }

    /// <summary>
    /// An error code that is not a short word of safe characters is dropped before it reaches the exception message or
    /// a log line, so Paystack cannot put free text, markup or a flood into either.
    /// </summary>
    /// <param name="code">The error code Paystack answers, as the text inside the JSON string.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("has space")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("line\\nbreak")]
    [InlineData("caf\\u00e9")]
    [InlineData("a/b")]
    [InlineData("")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task VerifyAsync_ErrorCodeNotOfSafeShape_IsLeftOutOfTheMessageAndTheLog(string code)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.BadRequest, PaystackSamples.Error(code));
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal("Paystack verify transaction failed: HTTP 400.", ex.Message);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal("Paystack verify transaction answered HTTP 400", warning.Message);
    }

    /// <summary>
    /// An error code of the longest allowed length and of the allowed characters is reported.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_ErrorCodeAtTheLimit_IsReported()
    {
        var code = new string('a', PaystackErrorWire.MaxCodeLength);
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.BadRequest, PaystackSamples.Error(code));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal($"Paystack verify transaction failed: HTTP 400 {code}.", ex.Message);
    }

    /// <summary>
    /// A call that is not answered within the timeout on the clock of the client fails as a transport failure; one that
    /// is still inside the timeout does not.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_NobodyAnswers_TimesOutOnTheClockOfTheClient()
    {
        var time = new FakeTimeProvider();
        var logger = new CapturingLogger<PaystackApiClientTests>();
        var client = CreateClient(new HangingHttpMessageHandler(), logger, time);

        var call = client.VerifyAsync(PaystackSamples.Reference, CancellationToken.None);
        time.Advance(PaystackApiClient.RequestTimeout - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(2));
        var ex = await Assert.ThrowsAsync<PaystackApiException>(() => call);

        Assert.Equal(PaystackFailureKind.Transport, ex.Kind);
        Assert.Equal("Paystack verify transaction failed: no usable response.", ex.Message);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal("Paystack verify transaction timed out", warning.Message);
    }

    /// <summary>
    /// A broken connection fails as a transport failure, and neither the exception, with its text and its stack, nor
    /// the log carries the key or what the connection fault said.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_ConnectionBreaks_ThrowsATransportFailureThatRevealsNothingOfTheFault()
    {
        var handler = new FakeHttpMessageHandler();
        handler.Fail(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            new HttpRequestException("connection reset, key " + GatewayHarness.ApiKey));
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Transport, ex.Kind);
        Assert.Null(ex.InnerException);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("connection reset", ex.ToString(), StringComparison.Ordinal);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal("Paystack verify transaction could not reach Paystack: Transport", warning.Message);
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
    /// A success answer that is not JSON, says it did not work, or has no data is a failure of the call.
    /// </summary>
    /// <param name="body">The answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("not json")]
    [InlineData("{\"status\":true}")]
    [InlineData("{\"status\":false,\"data\":{\"status\":\"success\"}}")]
    [InlineData("{\"data\":{\"status\":\"success\"}}")]
    [InlineData("{\"Status\":true,\"Data\":{\"status\":\"success\"}}")]
    public async Task VerifyAsync_UnreadableSuccessBody_ThrowsAnUnreadableAnswerFailure(string body)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, body);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.UnreadableAnswer, ex.Kind);
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    /// An answer whose declared length is over the limit is refused as unreadable before its body is read.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_DeclaredLengthOverTheLimit_IsRefusedAsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        var body = PaddedTransaction(PaystackApiClient.MaxResponseBytes + 1);
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, body);
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.UnreadableAnswer, ex.Kind);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal("Paystack verify transaction answered more than 1048576 bytes", warning.Message);
    }

    /// <summary>
    /// An answer that declares no length is cut off when it passes the limit and refused as unreadable, so a chunked
    /// answer cannot be buffered without bound.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_UndeclaredLengthOverTheLimit_IsRefusedAsUnreadable()
    {
        var handler = new FakeHttpMessageHandler();
        var body = PaddedTransaction(PaystackApiClient.MaxResponseBytes + 1);
        handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, body, WithoutLength: true));

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.UnreadableAnswer, ex.Kind);
    }

    /// <summary>
    /// An answer of exactly the limit is read, with or without a declared length.
    /// </summary>
    /// <param name="withoutLength">Whether the answer declares no length.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyAsync_AnswerOfExactlyTheLimit_IsRead(bool withoutLength)
    {
        var handler = new FakeHttpMessageHandler();
        var body = PaddedTransaction(PaystackApiClient.MaxResponseBytes);
        handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, body, WithoutLength: withoutLength));

        var transaction = await CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(PaystackTransactionStatus.Success, transaction.Status);
    }

    /// <summary>
    /// A failure answer larger than the limit is still a failure of its status, with no error code taken from the part
    /// that was too large.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task VerifyAsync_FailureAnswerOverTheLimit_ReportsTheStatusOnly()
    {
        var handler = new FakeHttpMessageHandler();
        var body = PaddedTransaction(PaystackApiClient.MaxResponseBytes + 1);
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.BadRequest, body);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal("Paystack verify transaction failed: HTTP 400.", ex.Message);
    }

    /// <summary>
    /// A redirect is refused instead of followed or trusted, whichever status carries it.
    /// </summary>
    /// <param name="status">The redirect status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.MovedPermanently)]
    [InlineData(HttpStatusCode.Found)]
    [InlineData(HttpStatusCode.TemporaryRedirect)]
    [InlineData(HttpStatusCode.PermanentRedirect)]
    public async Task VerifyAsync_RedirectStatus_IsRefused(HttpStatusCode status)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(HttpMethod.Get, PaystackSamples.VerifyPath, status, string.Empty);
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Redirected, ex.Kind);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(
            $"Paystack verify transaction was redirected (HTTP {(int)status})", warning.Message);
    }

    /// <summary>
    /// A success answer that was given by another address than the one called, because a redirect was followed on the
    /// way, is refused: it is not Paystack's API answering.
    /// </summary>
    /// <param name="address">The address the answer came from.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("https://evil.example/transaction/verify/INV-1001")]
    [InlineData("https://api.paystack.co.evil.example/transaction/verify/INV-1001")]
    [InlineData("http://api.paystack.co/transaction/verify/INV-1001")]
    [InlineData("https://api.paystack.co:8443/transaction/verify/INV-1001")]
    public async Task VerifyAsync_AnswerFromAnotherAddress_IsRefused(string address)
    {
        var handler = new FakeHttpMessageHandler();
        handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            new FakeReply(HttpStatusCode.OK, PaystackSamples.Transaction("success"), AnsweredFrom: new Uri(address)));
        var logger = new CapturingLogger<PaystackApiClientTests>();

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => CreateClient(handler, logger).VerifyAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Redirected, ex.Kind);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal("Paystack verify transaction was answered from another address", warning.Message);
    }

    /// <summary>
    /// The HTTP client the plugin sends on does not follow a redirect, which is the rule a host of 3.7.0 or later keeps
    /// for the client it gives a payment plugin; the SDK contract check proves it against a local listener.
    /// </summary>
    /// <returns>A task that completes when the check has run.</returns>
    [Fact]
    public async Task HttpClient_RedirectAnswer_IsNotFollowed()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }));
    }

    /// <summary>
    /// The refund list is read in the order it is given, a numeric id also when it is written as text, and each status
    /// word is read once into the plugin's own status.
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
                PaystackSamples.RefundObject("\"12\"", "failed", "second"),
                PaystackSamples.RefundObject("13", "PROCESSED", "third")));

        var list = await CreateClient(handler).ListRefundsAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(new[] { "11", "12", "13" }, list.Select(r => r.Id).ToArray());
        Assert.Equal(
            new[] { PaystackRefundStatus.Processed, PaystackRefundStatus.Failed, PaystackRefundStatus.Unknown },
            list.Select(r => r.Status).ToArray());
        Assert.Equal(new[] { "first", "second", "third" }, list.Select(r => r.MerchantNote).ToArray());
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
    /// Options with the same key are the same, and options with another key, in any letter case, are not.
    /// </summary>
    [Fact]
    public void ClientOptions_SameAs_ComparesTheKeyExactly()
    {
        var options = new PaystackClientOptions("sk_test_one");

        Assert.True(options.SameAs(new PaystackClientOptions("sk_test_one")));
        Assert.False(options.SameAs(new PaystackClientOptions("sk_test_two")));
        Assert.False(options.SameAs(new PaystackClientOptions("SK_TEST_ONE")));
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
