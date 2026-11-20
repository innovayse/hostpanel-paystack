namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;

/// <summary>
/// The secret key a <see cref="PaystackApiClient"/> calls Paystack with.
/// </summary>
internal sealed class PaystackClientOptions
{
    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="apiKey">The secret key; never empty.</param>
    /// <exception cref="ArgumentException"><paramref name="apiKey"/> is empty.</exception>
    public PaystackClientOptions(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);

        ApiKey = apiKey;
    }

    /// <summary>
    /// Gets the secret key; never written to a log or an exception message.
    /// </summary>
    public string ApiKey { get; }

    /// <summary>
    /// Tells whether another set of options would call Paystack the same way, so a client built for it can be reused.
    /// </summary>
    /// <param name="other">The other options.</param>
    /// <returns><see langword="true"/> when both hold the same secret key.</returns>
    public bool SameAs(PaystackClientOptions other)
    {
        return string.Equals(ApiKey, other.ApiKey, StringComparison.Ordinal);
    }

    /// <summary>
    /// Describes the options without the key, so a log line or a failed assertion cannot leak it.
    /// </summary>
    /// <returns>The description.</returns>
    public override string ToString()
    {
        return "PaystackClientOptions { ApiKey = *** }";
    }
}
