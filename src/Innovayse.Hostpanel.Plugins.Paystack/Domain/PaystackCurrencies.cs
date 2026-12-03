namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// The currencies this plugin charges in. Each has two decimals, so Paystack's lowest unit is the host's minor unit.
/// Other currencies Paystack may offer are left out until their lowest unit has been confirmed.
/// </summary>
internal static class PaystackCurrencies
{
    /// <summary>
    /// The currencies offered in the <c>currency</c> setting.
    /// </summary>
    private static readonly PaystackCurrency[] Supported =
    [
        new("GHS", "936"),
        new("KES", "404"),
        new("NGN", "566"),
        new("USD", "840"),
        new("ZAR", "710"),
    ];

    /// <summary>
    /// Gets every currency this plugin charges in.
    /// </summary>
    public static IReadOnlyList<PaystackCurrency> All => Supported;

    /// <summary>
    /// Finds a currency by its ISO 4217 numeric code, the form the host uses.
    /// </summary>
    /// <param name="numeric">The code, for example <c>566</c>; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static PaystackCurrency? FromNumeric(string? numeric)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Numeric, numeric, StringComparison.Ordinal));
    }

    /// <summary>
    /// Finds a currency by its alphabetic code.
    /// </summary>
    /// <param name="alpha">The code, in any case; may be <see langword="null"/>.</param>
    /// <returns>The currency, or <see langword="null"/> when this plugin does not charge in it.</returns>
    public static PaystackCurrency? FromAlpha(string? alpha)
    {
        return Supported.FirstOrDefault(c => string.Equals(c.Alpha, alpha, StringComparison.OrdinalIgnoreCase));
    }
}
