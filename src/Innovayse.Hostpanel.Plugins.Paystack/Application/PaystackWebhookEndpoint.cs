using System.Net;
using System.Net.Mime;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application;

/// <summary>
/// Receives the Paystack webhook the host forwards to the plugin's callback route. A delivery is a hint and never
/// proof: the endpoint never marks a payment paid. For a signed <c>charge.success</c>, or a signed refund event, it
/// asks the host to read the order, and the host then calls <see cref="PaystackPaymentGateway.GetStatusAsync"/>, which reads Paystack's own
/// state.
/// </summary>
/// <remarks>
/// The signature is the HMAC SHA-512 of the raw body made with the secret key, and it is checked before the body is
/// read as JSON. A missing, wrong or unverifiable signature is refused with a plain answer that says nothing about why.
/// Paystack delivers again anything that is not answered 200, so a signed event the plugin does not act on, or one that
/// names a transaction this plugin could not have made, is acknowledged. A host without the payment capability still
/// gets an acknowledgement: the host reads pending orders on its own schedule.
/// </remarks>
internal sealed class PaystackWebhookEndpoint
{
    /// <summary>
    /// The callback path declared in <c>plugin.json</c> under <c>api.callbacks</c>; the host serves it at
    /// <c>/api/plugins/paystack/callback/webhook</c>.
    /// </summary>
    public const string Route = "/webhook";

    /// <summary>
    /// The most bytes a delivery body may have. It is the plugin's own bound, far above the size of an event, and it is
    /// checked before the body is hashed, so a request nobody has verified yet cannot make the plugin work on an
    /// arbitrarily large document.
    /// </summary>
    public const int MaxBodyBytes = 256 * 1024;

    /// <summary>
    /// The media type of every answer: Paystack reads only the status.
    /// </summary>
    private const string TextPlain = MediaTypeNames.Text.Plain + "; charset=utf-8";

    /// <summary>
    /// The body of an accepted delivery.
    /// </summary>
    private const string Acknowledged = "ok";

    /// <summary>
    /// The body of a delivery that failed verification; it names nothing about why, so it teaches nothing.
    /// </summary>
    private const string Refused = "Invalid webhook";

    /// <summary>
    /// The error code of the problem answered for a call that is not the declared route.
    /// </summary>
    private const string RouteNotFoundCode = "route_not_found";

    /// <summary>
    /// The secret key that signs deliveries, or <see langword="null"/> when none is saved; never written to a log.
    /// </summary>
    private readonly string? _secretKey;

    /// <summary>
    /// Structured logger; it never receives a header, a body or the key.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaystackWebhookEndpoint"/> class.
    /// </summary>
    /// <param name="secretKey">The key that signs deliveries, or <see langword="null"/> when none is saved.</param>
    /// <param name="logger">Structured logger.</param>
    public PaystackWebhookEndpoint(string? secretKey, ILogger logger)
    {
        _secretKey = secretKey;
        _logger = logger;
    }

    /// <summary>
    /// Answers one delivery.
    /// </summary>
    /// <param name="call">The callback call the host forwarded: raw body and headers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A raw reply: 200 for an accepted delivery and 400 for a refused one.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || call.Route != Route)
        {
            // The host only forwards declared callback routes; this guards a call made some other way.
            return PluginReply.Problem((int)HttpStatusCode.NotFound, RouteNotFoundCode);
        }

        if (string.IsNullOrWhiteSpace(_secretKey))
        {
            _logger.LogWarning("A Paystack webhook arrived but the plugin has no secret key, so it cannot be verified");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        if (call.Body.Length > MaxBodyBytes)
        {
            _logger.LogWarning(
                "A Paystack webhook was refused: its body is larger than the {Limit} bytes allowed", MaxBodyBytes);
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        if (!PaystackWebhookSignature.IsValid(call.Body.Span, SingleHeader(call), _secretKey))
        {
            _logger.LogWarning("A Paystack webhook was refused: its signature is missing or does not match");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        var delivery = PaystackWebhookEvent.Read(call.Body);
        if (delivery is null)
        {
            _logger.LogWarning("A signed Paystack webhook was refused: its body is not an event");
            return Text(HttpStatusCode.BadRequest, Refused);
        }

        // Anything but a charge or a refund of a transaction this plugin could have made is none of its business, and
        // is acknowledged so Paystack does not deliver it again.
        if (delivery.Kind is PaystackWebhookEventKind.ChargeSuccess or PaystackWebhookEventKind.RefundChanged
            && PaystackReferences.IsValid(delivery.Reference)
            && call.Host is IPluginHostPaymentApi host)
        {
            await host.RequestOrderReadAsync(delivery.Reference, ct);
        }

        return Text(HttpStatusCode.OK, Acknowledged);
    }

    /// <summary>
    /// Builds a plain text answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The text.</param>
    /// <returns>The raw reply.</returns>
    private static PluginReply Text(HttpStatusCode status, string body)
    {
        return PluginReply.Raw((int)status, Encoding.UTF8.GetBytes(body), TextPlain);
    }

    /// <summary>
    /// Reads the signature header, which must be present exactly once.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The value, or <see langword="null"/> when the header is missing or sent more than once.</returns>
    private static string? SingleHeader(PluginCall call)
    {
        foreach (var (key, values) in call.Headers)
        {
            if (string.Equals(key, PaystackWebhookSignature.HeaderName, StringComparison.OrdinalIgnoreCase))
            {
                return values.Count == 1 ? values[0] : null;
            }
        }

        return null;
    }
}
