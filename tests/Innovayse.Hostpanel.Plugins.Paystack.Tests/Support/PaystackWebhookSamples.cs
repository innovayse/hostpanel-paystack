using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// Webhook deliveries as the host forwards them to the plugin.
/// </summary>
internal static class PaystackWebhookSamples
{
    /// <summary>
    /// The name of the header that carries the signature, as the host forwards it.
    /// </summary>
    public const string SignatureHeader = "x-paystack-signature";

    /// <summary>
    /// Builds the body of a delivery.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="reference">The reference the delivery names.</param>
    /// <returns>The JSON.</returns>
    public static string Body(string eventName = "charge.success", string reference = PaystackSamples.Reference)
    {
        return "{\"event\":\"" + eventName + "\",\"data\":{\"id\":302961,\"status\":\"success\",\"reference\":\""
            + reference + "\",\"amount\":1050000,\"currency\":\"NGN\"}}";
    }

    /// <summary>
    /// Signs a body the way Paystack does. It is written out here so the tests do not check the plugin against its own
    /// code.
    /// </summary>
    /// <param name="body">The body.</param>
    /// <param name="key">The secret key.</param>
    /// <returns>The lower case hexadecimal HMAC SHA-512 of the bytes.</returns>
    public static string Sign(string body, string key = GatewayHarness.ApiKey)
    {
        using var hmac = new HMACSHA512(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }

    /// <summary>
    /// Builds the call the host forwards for a delivery.
    /// </summary>
    /// <param name="body">The request body.</param>
    /// <param name="signature">The signature header value, or <see langword="null"/> to send none.</param>
    /// <param name="host">The host facts of the call.</param>
    /// <param name="area">The area the call came through.</param>
    /// <param name="route">The declared route that matched.</param>
    /// <returns>The call.</returns>
    public static PluginCall Delivery(
        string body,
        string? signature,
        IPluginHostApi host,
        PluginArea area = PluginArea.Callback,
        string route = "/webhook")
    {
        var headers = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        if (signature is not null)
        {
            headers[SignatureHeader] = [signature];
        }

        return new PluginCall
        {
            Area = area,
            Method = PluginRouteMethod.Post,
            Route = route,
            Language = "en",
            Caller = new PluginCaller { UserRef = "callback" },
            Host = host,
            Store = new NoStore(),
            Headers = headers,
            Body = Encoding.UTF8.GetBytes(body),
            ContentType = "application/json",
        };
    }

    /// <summary>
    /// A plugin store the webhook never uses, so every member refuses and a test fails loudly if the plugin starts to.
    /// </summary>
    private sealed class NoStore : IPluginStore
    {
        /// <inheritdoc/>
        public Task<string?> GetAsync(string key, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task SetAsync(string key, string value, CancellationToken ct)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public Task<bool> RemoveAsync(string key, CancellationToken ct)
        {
            throw new NotSupportedException();
        }
    }
}
