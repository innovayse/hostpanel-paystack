using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Checks a secret key against the mode it is used in, so a live key is never used while the mode is test, a test key
/// is never used while the mode is live, and a key of unknown kind (a public key, for one) is never used at all.
/// </summary>
internal static class PaystackApiKeys
{
    /// <summary>
    /// The prefix of a test secret key.
    /// </summary>
    public const string TestPrefix = "sk_test_";

    /// <summary>
    /// The prefix of a live secret key.
    /// </summary>
    public const string LivePrefix = "sk_live_";

    /// <summary>
    /// Tells whether a key may be used in a mode. Only a test key suits the test mode and only a live key suits the
    /// live mode; a key with any other prefix is refused.
    /// </summary>
    /// <param name="mode">The configured mode.</param>
    /// <param name="apiKey">The secret key.</param>
    /// <returns><see langword="true"/> only when the key prefix names the environment of the mode.</returns>
    public static bool Suits(PaystackMode mode, string apiKey)
    {
        return mode switch
        {
            PaystackMode.Test => apiKey.StartsWith(TestPrefix, StringComparison.Ordinal),
            PaystackMode.Live => apiKey.StartsWith(LivePrefix, StringComparison.Ordinal),
            _ => false,
        };
    }
}
