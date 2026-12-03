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
    /// Whether the plugin charges in every currency it supports, not only the configured one.
    /// </summary>
    public const string AllCurrencies = "all_currencies";

    /// <summary>
    /// The channels the checkout offers, as words separated by commas.
    /// </summary>
    public const string Channels = "channels";

    /// <summary>
    /// The code of the transaction split every payment is shared by.
    /// </summary>
    public const string SplitCode = "split_code";

    /// <summary>
    /// The code of the subaccount every payment is shared with.
    /// </summary>
    public const string Subaccount = "subaccount";
}
