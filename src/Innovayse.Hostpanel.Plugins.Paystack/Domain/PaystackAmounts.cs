namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// The conversion between Paystack's amount and the host's integer minor units. Paystack counts an amount in the lowest
/// unit of the currency (kobo, pesewas, cents), which is exactly the host's minor unit, so nothing is scaled and
/// nothing is rounded: an amount is either a whole number of minor units that fits, or it is not usable. It lives here
/// so no other place reads one.
/// </summary>
internal static class PaystackAmounts
{
    /// <summary>
    /// Reads the amount of a transaction back into minor units.
    /// </summary>
    /// <param name="amount">The amount as Paystack stated it; may be <see langword="null"/>.</param>
    /// <returns>
    /// The amount in minor units, or <see langword="null"/> when it is missing, not positive, not a whole number or too
    /// large for the host's unit.
    /// </returns>
    public static long? ToMinor(decimal? amount)
    {
        if (amount is not { } value || value <= 0 || decimal.Truncate(value) != value || value > long.MaxValue)
        {
            return null;
        }

        return (long)value;
    }
}
