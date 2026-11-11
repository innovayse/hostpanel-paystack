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
/// a <see cref="PaystackApiException"/> and never logs or reports the secret key or a response body.
/// </summary>
internal sealed class PaystackApiClient : IPaystackApi
{
    /// <summary>
    /// The media type of every request body and of the answer this plugin asks for.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The scheme of the secret key.
    /// </summary>
    private const string BearerScheme = "Bearer";

    /// <summary>
    /// The longest one call to Paystack may take before it counts as a transport failure.
    /// </summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How the JSON answers of Paystack are read: property names are given on the wire records.
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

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
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The secret key.</param>
    /// <param name="logger">Structured logger.</param>
    public PaystackApiClient(HttpClient http, PaystackClientOptions options, ILogger logger)
    {
        _http = http;
        _options = options;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackCheckout> InitializeAsync(
        PaymentInstruction instruction, PaystackCurrency currency, string payerEmail, CancellationToken ct)
    {
        var body = PaystackRequests.Initialize(instruction, currency, payerEmail);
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
    /// Paystack answered with a failure status, or could not be reached in time.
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

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(RequestTimeout);
        try
        {
            using var response = await _http.SendAsync(request, timeout.Token);
            var text = await response.Content.ReadAsStringAsync(timeout.Token);
            if (response.IsSuccessStatusCode)
            {
                return text;
            }

            throw Failure(operation, (int)response.StatusCode, text);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // Only the timeout fired: the caller did not cancel.
            _logger.LogWarning("Paystack {Operation} timed out", operation);
            throw new PaystackApiException(operation, PaystackFailureKind.Transport, innerException: ex);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning("Paystack {Operation} could not reach Paystack: {Reason}", operation, ex.GetType().Name);
            throw new PaystackApiException(operation, PaystackFailureKind.Transport, innerException: ex);
        }
    }

    /// <summary>
    /// Builds the exception for a failure answer, taking only the error code from the body.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="httpStatus">The HTTP status.</param>
    /// <param name="text">The response body text; read for the one safe field and discarded.</param>
    /// <returns>The exception.</returns>
    private PaystackApiException Failure(string operation, int httpStatus, string text)
    {
        string? code = null;
        try
        {
            code = JsonSerializer.Deserialize<PaystackErrorWire>(text, JsonOptions)?.Code;
        }
        catch (JsonException)
        {
            // An HTML or empty error page: the status alone is reported.
        }

        _logger.LogWarning("Paystack {Operation} answered HTTP {Status} {ErrorCode}", operation, httpStatus, code);
        var kind = httpStatus == (int)HttpStatusCode.NotFound
            ? PaystackFailureKind.NotFound
            : PaystackFailureKind.Refused;
        return new PaystackApiException(operation, kind, httpStatus, code);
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
            var envelope = JsonSerializer.Deserialize<PaystackEnvelopeWire<T>>(text, JsonOptions);
            return envelope is { Status: true }
                ? envelope
                : throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer);
        }
        catch (JsonException ex)
        {
            throw new PaystackApiException(operation, PaystackFailureKind.UnreadableAnswer, innerException: ex);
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
