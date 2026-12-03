using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
/// Low-level HTTP client for the Paystack APIs this plugin uses: transactions, customers and refunds. It turns every failure into
/// a <see cref="PaystackApiException"/> and never logs or reports the secret key or a response body. Through
/// <see cref="PluginHttp"/> it reads at most <see cref="MaxResponseBytes"/> of an answer, gives a call
/// <see cref="RequestTimeout"/> on its clock, and refuses an answer that is a redirect or comes from another address
/// than the one called.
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
    /// The warning for a call that took longer than <see cref="RequestTimeout"/>.
    /// </summary>
    private const string TimeoutTemplate = "Paystack {Operation} timed out";

    /// <summary>
    /// The warning for a call that got no response, naming only the kind of fault.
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
    /// The warning for a redirect, which the host does not follow and this plugin never trusts.
    /// </summary>
    private const string RedirectTemplate = "Paystack {Operation} was redirected (HTTP {Status})";

    /// <summary>
    /// The warning for an answer given by another address than the one called.
    /// </summary>
    private const string AnotherAddressTemplate = "Paystack {Operation} was answered from another address";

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
    /// The shared HTTP steps: the deadline, the bounded read and the check of where an answer came from.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>
    /// Initializes the client.
    /// </summary>
    /// <param name="http">HTTP client used for every call.</param>
    /// <param name="options">The secret key.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="pluginHttp">The shared HTTP steps, built on the clock the timeout of a call runs on.</param>
    public PaystackApiClient(HttpClient http, PaystackClientOptions options, ILogger logger, PluginHttp pluginHttp)
    {
        _http = http;
        _options = options;
        _logger = logger;
        _pluginHttp = pluginHttp;
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackCheckout> InitializeAsync(
        PaymentInstruction instruction,
        string reference,
        PaystackCurrency currency,
        string payerEmail,
        PaystackCheckoutOptions options,
        CancellationToken ct)
    {
        var body = PaystackRequests.Initialize(instruction, reference, currency, payerEmail, options);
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
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackRefund> FetchRefundAsync(string refundId, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Get, PaystackEndpoints.Refund(refundId), PaystackOperations.FetchRefund, null, ct);
        return Read<PaystackRefundWire>(text, PaystackOperations.FetchRefund).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackCustomer?> FindCustomerAsync(string codeOrEmail, CancellationToken ct)
    {
        try
        {
            var text = await SendAsync(
                HttpMethod.Get, PaystackEndpoints.Customer(codeOrEmail), PaystackOperations.FetchCustomer, null, ct);
            return Read<PaystackCustomerWire>(text, PaystackOperations.FetchCustomer).ToDomain();
        }
        catch (PaystackApiException ex) when (ex.Kind == PaystackFailureKind.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackTransaction?> FindTransactionAsync(string reference, CancellationToken ct)
    {
        try
        {
            return await VerifyAsync(reference, ct);
        }
        catch (PaystackApiException ex) when (ex.Kind == PaystackFailureKind.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackCustomer> CreateCustomerAsync(string email, string? name, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Post,
            PaystackEndpoints.Customers,
            PaystackOperations.CreateCustomer,
            PaystackRequests.Customer(email, name),
            ct);
        return Read<PaystackCustomerWire>(text, PaystackOperations.CreateCustomer).ToDomain();
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaystackTransaction?> ChargeAuthorizationAsync(
        string email,
        long amountMinor,
        string authorizationCode,
        string reference,
        PaystackCurrency currency,
        PaystackSplit split,
        CancellationToken ct)
    {
        var body = PaystackRequests.Charge(email, amountMinor, authorizationCode, reference, currency, split);
        try
        {
            var text = await SendAsync(
                HttpMethod.Post,
                PaystackEndpoints.ChargeAuthorization,
                PaystackOperations.ChargeAuthorization,
                body,
                ct);
            return Read<PaystackTransactionWire>(text, PaystackOperations.ChargeAuthorization).ToDomain();
        }
        catch (PaystackApiException ex) when (ex.HttpStatus == HttpStatusCode.BadRequest)
        {
            // Paystack refused the request itself, which is final; any other failure leaves the outcome unknown.
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task DeactivateAuthorizationAsync(string authorizationCode, CancellationToken ct)
    {
        var text = await SendAsync(
            HttpMethod.Post,
            PaystackEndpoints.DeactivateAuthorization,
            PaystackOperations.DeactivateAuthorization,
            PaystackRequests.Deactivate(authorizationCode),
            ct);

        // The answer carries nothing this plugin needs, but it must say the call worked.
        ReadEnvelope<System.Text.Json.JsonElement?>(text, PaystackOperations.DeactivateAuthorization);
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
    /// <exception cref="OperationCanceledException"><paramref name="ct"/> was cancelled.</exception>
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

        try
        {
            // Only the headers are awaited here, so an answer is checked and bounded before it is buffered.
            using var response = await _pluginHttp.SendAsync(_http, request, RequestTimeout, ct);
            if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
            {
                _logger.LogWarning(RedirectTemplate, operation, (int)response.StatusCode);
                throw new PaystackApiException(operation, PaystackFailureKind.Redirected);
            }

            PluginHttp.EnsureFinalHost(response, request.RequestUri!);

            var text = await ReadTextAsync(response, ct);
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
        catch (PluginHttpException ex)
        {
            throw Translate(ex, operation);
        }
    }

    /// <summary>
    /// Reads the body of an answer as text, never more than <see cref="MaxResponseBytes"/>.
    /// </summary>
    /// <param name="response">The answer.</param>
    /// <param name="ct">Cancellation token of the caller.</param>
    /// <returns>The body text, or <see langword="null"/> when the body is larger than the limit.</returns>
    /// <exception cref="PluginHttpException">The body could not be read in time or the connection failed.</exception>
    private async Task<string?> ReadTextAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var bytes = await _pluginHttp.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (PluginHttpException ex) when (ex.Fault == PluginHttpFault.TooLarge)
        {
            return null;
        }
    }

    /// <summary>
    /// Turns a fault of the shared HTTP steps into this plugin's own exception and logs it without the address.
    /// </summary>
    /// <param name="fault">The fault; a body over the limit is handled where it is read and never arrives here.</param>
    /// <param name="operation">What was being done.</param>
    /// <returns>The exception to throw.</returns>
    private PaystackApiException Translate(PluginHttpException fault, string operation)
    {
        switch (fault.Fault)
        {
            case PluginHttpFault.UnexpectedHost:
                _logger.LogWarning(AnotherAddressTemplate, operation);
                return new PaystackApiException(operation, PaystackFailureKind.Redirected);
            case PluginHttpFault.TimedOut:
                _logger.LogWarning(TimeoutTemplate, operation);
                return new PaystackApiException(operation, PaystackFailureKind.Transport);
            default:
                _logger.LogWarning(UnreachableTemplate, operation, fault.Fault);
                return new PaystackApiException(operation, PaystackFailureKind.Transport);
        }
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
