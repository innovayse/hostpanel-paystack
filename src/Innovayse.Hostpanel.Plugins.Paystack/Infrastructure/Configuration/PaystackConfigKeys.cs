namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;

/// <summary>
/// The setting keys of this plugin, exactly as <c>plugin.json</c> declares them.
/// </summary>
internal static class PaystackConfigKeys
{
    /// <summary>
    /// The Paystack secret key; stored encrypted by the host.
    /// </summary>
    public const string ApiKey = "api_key";

    /// <summary>
    /// The environment, <c>test</c> or <c>live</c>.
    /// </summary>
    public const string Mode = "mode";

    /// <summary>
    /// The alphabetic ISO 4217 currency the plugin charges in.
    /// </summary>
    public const string Currency = "currency";

    /// <summary>
    /// The email address Paystack records as the customer of a payment when the host passes none.
    /// </summary>
    public const string PayerEmail = "payer_email";
}
