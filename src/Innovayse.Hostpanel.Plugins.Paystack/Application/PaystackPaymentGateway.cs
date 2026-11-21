using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application;

/// <summary>
/// Paystack payment gateway plugin. A payment is a Paystack transaction for one invoice amount, referenced by the host
/// order number; the payer is sent to the hosted checkout address Paystack returns and pays there. The plugin reads the
/// transaction by its reference when the host asks for the status, and refunds through Paystack's refund API on
/// request. Payments settle only through that status call, which the host polls and which always reads Paystack's own
/// state. The webhook (<see cref="IPluginEndpoints"/>) is only a hint that asks the host to make that read sooner and
/// never settles anything. It does not implement <see cref="IPaymentCancelPlugin"/>: an unpaid transaction needs
/// no call and is simply never paid. The order number and the description go to Paystack as custom fields of the
/// transaction metadata. <see cref="PaymentInstruction.Language"/> is not used because Paystack's
/// checkout takes no language parameter, and <see cref="PaymentInstruction.CustomerRef"/> is not used because Paystack
/// links a payment to its customer by the payer email, not by a customer code. Configured from the admin Integrations
/// page through the <c>integration:paystack:*</c> settings.
/// </summary>
public sealed class PaystackPaymentGateway : PaymentGatewayBase, IPaymentPlugin, IPluginEndpoints
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "paystack";

    /// <summary>
    /// The currency used until an administrator picks another, so a fresh install charges nothing unexpected.
    /// </summary>
    private const string DefaultCurrency = "NGN";

    /// <summary>
    /// The <c>mode</c> setting value that selects Paystack's test environment.
    /// </summary>
    private const string TestModeName = "test";

    /// <summary>
    /// The <c>mode</c> setting value that selects Paystack's live environment.
    /// </summary>
    private const string LiveModeName = "live";

    /// <summary>
    /// HTTP client used for every call to Paystack.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The shared HTTP steps, on the clock the timeout of every call runs on.
    /// </summary>
    private readonly PluginHttp _pluginHttp;

    /// <summary>
    /// Guards <see cref="_client"/> and <see cref="_clientOptions"/>, which concurrent calls read and replace.
    /// </summary>
    private readonly object _clientGate = new();

    /// <summary>
    /// The settings the cached client was built for, or <see langword="null"/> before the first call.
    /// </summary>
    private PaystackClientOptions? _clientOptions;

    /// <summary>
    /// The cached client, kept while the secret key stays the same.
    /// </summary>
    private IPaystackApi? _client;

    /// <summary>
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger, also passed through to the API client.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public PaystackPaymentGateway(
        IConfiguration configuration,
        ILogger<PaystackPaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Initializes the gateway with an explicit HTTP client and the clock the timeout of every call runs on. Internal
    /// on purpose, so the activator only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not
    /// registered for injection) and tests can drive the clock.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger, also passed through to the API client.</param>
    /// <param name="httpClient">HTTP client used for Paystack calls.</param>
    /// <param name="time">The clock the timeout of every call runs on.</param>
    internal PaystackPaymentGateway(
        IConfiguration configuration,
        ILogger<PaystackPaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _http = httpClient;
        _pluginHttp = new PluginHttp(time);
    }

    /// <inheritdoc/>
    public string CurrencyCode => ConfiguredCurrency().Numeric;

    /// <inheritdoc/>
    /// <remarks>
    /// The host makes the order number unique per attempt and it is the Paystack reference, so a duplicate reference
    /// can only appear for a repeat within the same second, which meets Paystack's refusal of a reference it already
    /// holds instead of opening a second transaction.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="ArgumentException">The order number cannot be used as a Paystack reference.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or not usable (the key does not match the mode, the currency is not supported), the payment
    /// carries no payer email and the customer email setting is not an address, or Paystack named another
    /// transaction than the one asked for, or a checkout address that is not an https address on a Paystack host.
    /// </exception>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        var reference = PaystackReferences.ForPayment(instruction.OrderNumber);

        var checkout = await CreateClient()
            .InitializeAsync(instruction, reference, ConfiguredCurrency(), PayerEmailOf(instruction), ct);

        // The payer is sent to the address Paystack names, so it must be Paystack's own and not whatever an answer
        // says; and the transaction must be the one asked for, or it could never be read back.
        if (!string.Equals(checkout.Reference, reference, StringComparison.Ordinal)
            || !PaystackCheckoutUrls.IsPaystack(checkout.AuthorizationUrl))
        {
            throw new InvalidOperationException(
                "Paystack: the answer names another transaction or a checkout address that is not a Paystack address.");
        }

        return new PaymentSession(reference, checkout.AuthorizationUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or not usable (the key does not match the mode, the currency is not supported).
    /// </exception>
    /// <exception cref="PaystackApiException">
    /// Paystack refused the call for any reason other than not knowing the reference, or could not be reached, or its
    /// answer is unreadable.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);

        PaystackTransaction transaction;
        try
        {
            transaction = await CreateClient().VerifyAsync(gatewayOrderId, ct);
        }
        catch (PaystackApiException ex) when (ex.Kind == PaystackFailureKind.NotFound)
        {
            return PaystackTransactionStatusMapper.NotFound();
        }

        var reading = PaystackTransactionStatusMapper.Map(transaction, gatewayOrderId, ConfiguredCurrency());
        if (reading.PaidAnswerUnusable)
        {
            Logger.LogWarning(
                "Paystack reports transaction {Reference} as successful, but the answer does not match the request "
                + "or carries no usable amount or currency, so it is kept pending",
                gatewayOrderId);
        }

        return reading.Status;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// This overload carries no refund id, so it cannot tell a retry from a new refund and always makes one. The host
    /// calls <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or not usable, the answer is for another transaction, or the transaction holds no
    /// successful payment that can be refunded.
    /// </exception>
    /// <exception cref="PaystackApiException">Paystack refused the call or could not be reached.</exception>
    /// <exception cref="PaystackRefundNotDoneException">The refund Paystack made is not confirmed.</exception>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return RefundCoreAsync(gatewayOrderId, amountMinor, null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Paystack has no idempotency key for a refund. The host <see cref="RefundInstruction.RefundId"/> is written into
    /// the merchant note of the refund, and a retry lists the refunds of the transaction and finds its own by that
    /// note, exactly, before anything is sent. A refund found is answered instead of making a second one; a refund
    /// found whose outcome is not certain stops the call. No other refund is taken for it, so a refund made by hand in
    /// the Paystack dashboard is never mistaken for the host's.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">The gateway order id or the refund id is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// A setting is missing or not usable, the answer is for another transaction, or the transaction holds no
    /// successful payment that can be refunded.
    /// </exception>
    /// <exception cref="PaystackApiException">
    /// Paystack refused the call or could not be reached, or its refund list is unreadable or incomplete.
    /// </exception>
    /// <exception cref="PaystackRefundNotDoneException">
    /// An earlier refund under the same refund id, or the refund just made, is not confirmed.
    /// </exception>
    public Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(instruction.RefundId);
        return RefundCoreAsync(instruction.GatewayOrderId, instruction.AmountMinor, instruction.RefundId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Answers the Paystack webhook (<see cref="PaystackWebhookEndpoint"/>). The key is read per call, since the
    /// administrator may change it while the plugin is loaded.
    /// </remarks>
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var endpoint = new PaystackWebhookEndpoint(GetConfig(PaystackConfigKeys.ApiKey), Logger);
        return await endpoint.HandleAsync(call, ct);
    }

    /// <summary>
    /// Refunds a successful transaction.
    /// </summary>
    /// <param name="gatewayOrderId">The Paystack transaction reference.</param>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <param name="refundId">
    /// The host stable refund id, which makes a retry find its own refund, or <see langword="null"/> for a call that
    /// cannot be retried safely.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The Paystack refund id; the same one on a retry of a refund that happened.</returns>
    /// <exception cref="ArgumentException"><paramref name="gatewayOrderId"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is not above zero.</exception>
    /// <exception cref="InvalidOperationException">
    /// The answer is for another transaction, or the transaction holds no successful payment that can be refunded.
    /// </exception>
    /// <exception cref="PaystackApiException">
    /// Paystack refused the call or could not be reached, or its refund list is unreadable or incomplete.
    /// </exception>
    /// <exception cref="PaystackRefundNotDoneException">
    /// An earlier refund under the same refund id, or the refund just made, is not confirmed.
    /// </exception>
    private async Task<string> RefundCoreAsync(
        string gatewayOrderId, long amountMinor, string? refundId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amountMinor);

        var client = CreateClient();

        // The refunds are read first, so a retry of a refund that already happened is answered even when the
        // transaction no longer reads as an ordinary success (a fully refunded one does not).
        if (refundId is not null)
        {
            var refunds = await client.ListRefundsAsync(gatewayOrderId, ct);
            if (PaystackRefundLedger.FindEarlier(refunds, refundId) is { } earlier)
            {
                return EarlierReference(earlier, gatewayOrderId);
            }
        }

        var transaction = await client.VerifyAsync(gatewayOrderId, ct);
        if (!transaction.IsFor(gatewayOrderId) || !PaystackTransactionStatusMapper.IsSuccessful(transaction))
        {
            throw new InvalidOperationException("Paystack: the transaction has no successful payment to refund.");
        }

        // Paystack itself refuses a refund beyond what was paid.
        var refund = await client.CreateRefundAsync(
            gatewayOrderId, amountMinor, PaystackRefundLedger.NoteFor(refundId), ct);
        if (string.IsNullOrEmpty(refund.Id) || !PaystackRefundLedger.Counts(refund))
        {
            Logger.LogWarning(
                "Paystack refund of transaction {Reference} ended with status {Status}", gatewayOrderId, refund.Status);
            throw new PaystackRefundNotDoneException(refund.Status);
        }

        return refund.Id;
    }

    /// <summary>
    /// Answers the refund an earlier call of the same refund id made, when it stands.
    /// </summary>
    /// <param name="earlier">The refund found on record under the refund id.</param>
    /// <param name="gatewayOrderId">The Paystack transaction reference, for the log.</param>
    /// <returns>The id of the earlier refund.</returns>
    /// <exception cref="PaystackRefundNotDoneException">
    /// The earlier refund is not in a state that moves money back, or has no id; a second refund is not made.
    /// </exception>
    private string EarlierReference(PaystackRefund earlier, string gatewayOrderId)
    {
        if (string.IsNullOrEmpty(earlier.Id) || !PaystackRefundLedger.Counts(earlier))
        {
            Logger.LogWarning(
                "Paystack holds a refund of transaction {Reference} for this refund id with status {Status}, "
                + "so no second refund is made",
                gatewayOrderId,
                earlier.Status);
            throw new PaystackRefundNotDoneException(earlier.Status);
        }

        return earlier.Id;
    }

    /// <summary>
    /// Gets the low-level client for the plugin's current settings. The client is kept while the secret key stays the
    /// same; a changed key builds a new client.
    /// </summary>
    /// <returns>A configured <see cref="IPaystackApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The secret key is missing, the mode is not understood, or the key does not belong to the environment of the
    /// mode.
    /// </exception>
    private IPaystackApi CreateClient()
    {
        var mode = ConfiguredMode();
        var apiKey = Require(PaystackConfigKeys.ApiKey);

        // Fail closed before any call: a key must positively belong to the environment of the mode, so a live key is
        // never used in test mode, a test key never in live mode and a key of unknown origin never anywhere. The
        // message never carries the key.
        if (!PaystackApiKeys.Suits(mode, apiKey))
        {
            throw new InvalidOperationException(
                $"Paystack: the '{PaystackConfigKeys.ApiKey}' setting does not match the '{PaystackConfigKeys.Mode}' "
                + $"setting ({mode}): a test key starts with {PaystackApiKeys.TestPrefix} and a live key with "
                + $"{PaystackApiKeys.LivePrefix}.");
        }

        var options = new PaystackClientOptions(apiKey);

        // The gate covers only the swap, never a call to Paystack. The client is kept while the key stays the same, so
        // concurrent calls share it; a changed key builds a new one.
        lock (_clientGate)
        {
            if (_client is null || _clientOptions is null || !_clientOptions.SameAs(options))
            {
                _client = new PaystackApiClient(_http, options, Logger, _pluginHttp);
                _clientOptions = options;
            }

            return _client;
        }
    }

    /// <summary>
    /// Reads the <c>mode</c> setting; an empty one means the test environment, so a half-configured plugin moves no
    /// real money. The word is matched exactly, so a typo can never reach live money. The setting is kept beside the
    /// key on purpose: Paystack has one host and the key alone picks the environment, so the mode is the operator's
    /// stated intent and the key is checked against it (see <see cref="PaystackApiKeys.Suits"/>). A live key pasted
    /// into an install meant for testing is refused instead of moving real money, which a mode taken from the key
    /// could not tell.
    /// </summary>
    /// <returns>The mode.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting holds something other than exactly <c>test</c> or <c>live</c>.
    /// </exception>
    private PaystackMode ConfiguredMode()
    {
        var raw = GetConfig(PaystackConfigKeys.Mode);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return PaystackMode.Test;
        }

        return raw switch
        {
            TestModeName => PaystackMode.Test,
            LiveModeName => PaystackMode.Live,
            _ => throw new InvalidOperationException(
                $"Paystack: the '{PaystackConfigKeys.Mode}' setting must be '{TestModeName}' or '{LiveModeName}'."),
        };
    }

    /// <summary>
    /// Reads the <c>currency</c> setting, defaulting to Nigerian naira.
    /// </summary>
    /// <returns>The currency.</returns>
    /// <exception cref="InvalidOperationException">
    /// The setting names a currency this plugin does not charge in.
    /// </exception>
    private PaystackCurrency ConfiguredCurrency()
    {
        var raw = GetConfig(PaystackConfigKeys.Currency);
        var alpha = string.IsNullOrWhiteSpace(raw) ? DefaultCurrency : raw.Trim();
        return PaystackCurrencies.FromAlpha(alpha)
            ?? throw new InvalidOperationException($"Paystack: '{alpha}' is not a currency this plugin charges in.");
    }

    /// <summary>
    /// Picks the email address Paystack records as the customer of a payment: the address of the payer the host passes
    /// in the instruction, and only when the host knows none, the <c>payer_email</c> setting. The address is personal
    /// data, so it is never logged or put in a message.
    /// </summary>
    /// <param name="instruction">The payment being started.</param>
    /// <returns>The email address.</returns>
    /// <exception cref="InvalidOperationException">
    /// The instruction carries no usable address and the setting is missing or is not a plain email address.
    /// </exception>
    private string PayerEmailOf(PaymentInstruction instruction)
    {
        if (PaystackPayerEmails.IsValid(instruction.PayerEmail))
        {
            return instruction.PayerEmail;
        }

        var email = GetConfig(PaystackConfigKeys.PayerEmail)?.Trim();
        return PaystackPayerEmails.IsValid(email)
            ? email
            : throw new InvalidOperationException(
                $"Paystack: the payment carries no payer email and the '{PaystackConfigKeys.PayerEmail}' setting "
                + "is not an email address.");
    }

    /// <summary>
    /// Reads a required setting, throwing when it is not configured.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The setting value.</returns>
    /// <exception cref="InvalidOperationException">The setting is missing or empty.</exception>
    private string Require(string key)
    {
        var value = GetConfig(key);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Paystack: '{key}' setting is required.")
            : value;
    }
}
