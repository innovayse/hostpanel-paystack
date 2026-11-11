using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;

/// <summary>
/// Low-level HTTP client for the Paystack APIs this plugin uses: transactions and refunds. It turns every failure into
/// a <see cref="PaystackApiException"/> and never logs or reports the secret key or a response body. It reads at most
/// <see cref="MaxResponseBytes"/> of an answer, gives a call <see cref="RequestTimeout"/> on its clock, and refuses an
/// answer that is a redirect or comes from another address than the one called.
/// </summary>
internal sealed class PaystackApiClient : IPaystackApi
{
    /// <summary>
    /// The most bytes of one answer the client reads; a larger answer is refused instead of being buffered.
    /// </summary>
    public const int MaxResponseBytes = 1024 * 1024;

    /// <summary>
    /// The media type of every request body and of the answer this plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The scheme of the secret key.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// How many bytes one read of the answer takes.
    /// </summary>
    private const int ReadChunkBytes = 8192;

    /// <summary>
    /// The warning for a call that took longer than <see cref="RequestTimeout"/>.
    /// </summary>
    private const string TimeoutTemplate = "Paystack {Operation} timed out";

    /// <summary>
    /// The warning for a call that got no response.
    /// </summary>
    private const string UnreachableTemplate = "Paystack {Operation} could not reach Paystack: {Reason}";

    /// <summary>
    /// The warning for a failure answer that names no usable error code.
    /// </summary>
    private const string RefusalTemplate = "Paystack {Operation} answered HTTP {Status}";

    /// <summary>
    /// The warning for a failure answer that names a usable error code.
    /// </summary>
    private const string RefusalWithCodeTemplate = RefusalTemplate + " {ErrorCode}";

    /// <summary>
    /// The warning for a redirect or an answer from another address.
    /// </summary>
    private const string RedirectTemplate = "Paystack {Operation} was redirected or answered from another address "
        + "(HTTP {Status})";

    /// <summary>
    /// The warning for a success answer larger than <see cref="MaxResponseBytes"/>.
    /// </summary>
    private const string OversizeTemplate = "Paystack {Operation} answered more than {Limit} bytes";

    /// <summary>
    /// The longest one call to Paystack may take before it counts as a transport failure.
    /// </summary>
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP client used for every call to Paystack.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The secret key.
    /// </summary>
    private readonly PaystackClientOptions _options;

    /// <summary>
    /// Structured logger; the key and bodies are never logged.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// The clock the timeout of a call runs on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The secret key.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="time">The clock the timeout of a call runs on.</param>
    public PaystackApiClient(HttpClient http, PaystackClientOptions options, ILogger logger, TimeProvider time)
    {
        _http = http;
        _options = options;
        _logger = logger;
        _time = time;
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackCheckout> InitializeAsync(
        PaymentInstruction instruction,
        string reference,
        PaystackCurrency currency,
        string payerEmail,
        CancellationToken ct)
    {
        var body = PaystackRequests.Initialize(instruction, reference, currency, payerEmail);
        var text = await SendAsync(
            HttpMethod.Post, PaystackEndpoints.Initialize, PaystackOperations.Initialize, body, ct);
        return Read<PaystackInitializeWire>(text, PaystackOperations.Initialize).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackTransaction> VerifyAsync(string reference, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, PaystackEndpoints.Verify(reference), PaystackOperations.Verify, null, ct);
        return Read<PaystackTransactionWire>(text, PaystackOperations.Verify).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">
    /// Paystack refused the call or could not be reached, the list is unreadable, or it may hold more refunds than one
    /// page shows: it would then be incomplete, and a retried refund could not be told from a new one.
    /// </exception>
    public async Task<IReadOnlyList<PaystackRefund>> ListRefundsAsync(string reference, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, PaystackEndpoints.RefundsOf(reference), PaystackOperations.ListRefunds, null, ct);
        var page = ReadEnvelope<IReadOnlyList<PaystackRefundWire>>(text, PaystackOperations.ListRefunds);
        var refunds = page.Data
            ?? throw new PaystackApiException(PaystackOperations.ListRefunds, PaystackFailureKind.UnreadableAnswer);
        if ((page.Meta?.PageCount ?? 1) > 1 || refunds.Count >= PaystackEndpoints.MaxRefundsPerPage)
        {
            throw new PaystackApiException(PaystackOperations.ListRefunds, PaystackFailureKind.IncompleteRefundList);
        }

        return refunds.Select(r => r.ToDomain()).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackRefund> CreateRefundAsync(
        string reference, long amountMinor, string merchantNote, CancellationToken ct)
    {
        var body = PaystackRequests.Refund(reference, amountMinor, merchantNote);
        var text = await SendAsync(
            HttpMethod.Post, PaystackEndpoints.Refunds, PaystackOperations.CreateRefund, body, ct);
        return Read<PaystackRefundWire>(text, PaystackOperations.CreateRefund).ToDomain();
    }

    /// <summary>
    /// Sends an authorised call and returns the body of a success answer.
    /// </summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="path">The path below the host, with its query.</param>
    /// <param name="operation">What is being done, for the error message.</param>
    /// <param name="jsonBody">The JSON body, or <see langword="null"/> for none.</param>
    /// <param name="ct">
    /// Cancellation token of the caller; a cancellation the caller asked for stays a cancellation.
    /// </param>
    /// <returns>The response body text.</returns>
    /// <exception cref="PaystackApiException">
    /// Paystack answered with a failure status, with a redirect or from another address, or with a success answer
    /// larger than <see cref="MaxResponseBytes"/>, or could not be reached in time.
    /// </exception>
    private async Task<string> SendAsync(
        HttpMethod method, string path, string operation, string? jsonBody, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, new Uri(PaystackEndpoints.BaseAddress + path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        request.Headers.Authorization = new AuthenticationHeaderValue(BearerScheme, _options.ApiKey);
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonMediaType);
        }

        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            // Only the headers are awaited here, so an answer is checked and bounded before it is buffered.
            using var response = await _http.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
            if (IsRedirected(request, response))
            {
                _logger.LogWarning(RedirectTemplate, operation, (int)response.StatusCode);
                throw new PaystackApiException(operation, PaystackFailureKind.Redirected);
            }

            var text = await ReadBodyAsync(response.Content, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                throw Failure(operation, response.StatusCode, text);
            }

            if (text is null)
            {
                _logger.LogWarning(OversizeTemplate, operation, MaxResponseBytes);
                throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer);
            }

            return text;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning(TimeoutTemplate, operation);
            throw new PaystackApiException(operation, PaystackFailureKind.Transport);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(UnreachableTemplate, operation, ex.GetType().Name);
            throw new PaystackApiException(operation, PaystackFailureKind.Transport);
        }
    }

    /// <summary>
    /// Tells whether an answer is a redirect or was given by another address than the one called. The handler behind
    /// the HTTP client may follow redirects, so the address the answer finally came from is checked too.
    /// </summary>
    /// <param name="request">The request that was sent.</param>
    /// <param name="response">The answer.</param>
    /// <returns><see langword="true"/> when the answer is not Paystack's API answering the call.</returns>
    private static bool IsRedirected(HttpRequestMessage request, HttpResponseMessage response)
    {
        var called = request.RequestUri;
        var answeredFrom = response.RequestMessage?.RequestUri;
        var redirect = response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest;
        return redirect
            || called is null
            || answeredFrom is null
            || answeredFrom.Scheme != called.Scheme
            || answeredFrom.Authority != called.Authority;
    }

    /// <summary>
    /// Reads the body of an answer as text, never more than <see cref="MaxResponseBytes"/>: a declared length over the
    /// limit is refused before anything is read, and an answer without a declared length is cut off when it passes the
    /// limit.
    /// </summary>
    /// <param name="content">The content of the answer.</param>
    /// <param name="ct">Cancellation token; the timeout of the call included.</param>
    /// <returns>The body text, or <see langword="null"/> when the body is larger than the limit.</returns>
    private static async Task<string?> ReadBodyAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength is > MaxResponseBytes)
        {
            return null;
        }

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ReadChunkBytes];
        var read = await stream.ReadAsync(chunk, ct);
        while (read > 0)
        {
            if (buffer.Length + read > MaxResponseBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
            read = await stream.ReadAsync(chunk, ct);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only a bounded error code from the body.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">
    /// The response body text, read for the one safe field and discarded; <see langword="null"/> when the body was
    /// larger than the limit.
    /// </param>
    /// <returns>The exception.</returns>
    private PaystackApiException Failure(string operation, HttpStatusCode status, string? text)
    {
        string? code = null;
        if (text is not null)
        {
            try
            {
                code = JsonSerializer.Deserialize<PaystackErrorWire>(text)?.Bounded();
            }
            catch (JsonException)
            {
                // An HTML or empty error page: the status alone is reported.
            }
        }

        if (code is null)
        {
            _logger.LogWarning(RefusalTemplate, operation, (int)status);
        }
        else
        {
            _logger.LogWarning(RefusalWithCodeTemplate, operation, (int)status, code);
        }

        return new PaystackApiException(operation, KindOf(status), status, code);
    }

    /// <summary>
    /// Tells why a call failed from the HTTP status of the failure answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The kind of failure.</returns>
    private static PaystackFailureKind KindOf(HttpStatusCode status)
    {
        return status switch
        {
            HttpStatusCode.NotFound => PaystackFailureKind.NotFound,
            HttpStatusCode.TooManyRequests => PaystackFailureKind.RateLimited,
            >= HttpStatusCode.InternalServerError => PaystackFailureKind.ServerError,
            _ => PaystackFailureKind.Refused,
        };
    }

    /// <summary>
    /// Reads a success body into its envelope.
    /// </summary>
    /// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The envelope.</returns>
    /// <exception cref="PaystackApiException">
    /// The body is not the JSON the call promises, or does not say it worked.
    /// </exception>
    private static PaystackEnvelopeWire<T> ReadEnvelope<T>(string text, string operation)
    {
        try
        {
            var envelope = JsonSerializer.Deserialize<PaystackEnvelopeWire<T>>(text);
            return envelope is { Status: true }
                ? envelope
                : throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer);
        }
        catch (JsonException)
        {
            throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer);
        }
    }

    /// <summary>
    /// Reads a success body into the resource it carries.
    /// </summary>
    /// <typeparam name="T">The wire record of the resource.</typeparam>
    /// <param name="text">The response body text.</param>
    /// <param name="operation">What was being done, for the error message.</param>
    /// <returns>The resource.</returns>
    /// <exception cref="PaystackApiException">
    /// The body is not the JSON the call promises or has no <c>data</c>.
    /// </exception>
    private static T Read<T>(string text, string operation)
        where T : class
    {
        return ReadEnvelope<T>(text, operation).Data
            ?? throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer);
    }
}
