using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// What Paystack keeps of a payment method after a payment, which a later charge can use without the payer: the
/// authorization of a transaction or of a customer.
/// </summary>
/// <param name="Code">The authorization code, for example <c>AUTH_xxx</c>; the method reference of the host.</param>
/// <param name="Reusable">Whether Paystack allows the authorization to be charged again.</param>
/// <param name="Channel">The channel the payer used, or <see langword="null"/> when it is not one the plugin knows.</param>
/// <param name="Brand">The card network or bank, for display, or <see langword="null"/>.</param>
/// <param name="Last4">The last four digits, for display, or <see langword="null"/>.</param>
/// <param name="ExpiryMonth">The expiry month from 1 to 12, or 0 when there is none.</param>
/// <param name="ExpiryYear">The four digit expiry year, or 0 when there is none.</param>
internal sealed record PaystackAuthorization(
    string? Code,
    bool Reusable,
    PaystackChannel? Channel,
    string? Brand,
    string? Last4,
    int ExpiryMonth,
    int ExpiryYear)
{
    /// <summary>
    /// Tells whether the authorization can be charged now: Paystack calls it reusable, its code is well formed, it is a
    /// card (the only channel this plugin stores) and it has not expired.
    /// </summary>
    /// <param name="now">The current time, from the injected clock.</param>
    /// <returns><see langword="true"/> when a charge of it may be tried.</returns>
    public bool IsChargeable(DateTimeOffset now)
    {
        return Reusable
            && PaystackIdentifiers.IsAuthorizationCode(Code)
            && Channel == PaystackChannel.Card
            && !IsExpired(now);
    }

    /// <summary>
    /// Tells whether the card has expired: it is good through the last day of its expiry month.
    /// </summary>
    /// <param name="now">The current time.</param>
    /// <returns><see langword="true"/> when the expiry month is over.</returns>
    private bool IsExpired(DateTimeOffset now)
    {
        if (ExpiryMonth is < 1 or > 12 || ExpiryYear < 1)
        {
            return false;
        }

        return ExpiryYear < now.Year || (ExpiryYear == now.Year && ExpiryMonth < now.Month);
    }
}
