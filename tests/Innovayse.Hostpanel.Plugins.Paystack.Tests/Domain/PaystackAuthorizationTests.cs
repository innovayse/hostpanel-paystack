using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// When an authorization can be charged again.
/// </summary>
public sealed class PaystackAuthorizationTests
{
    /// <summary>
    /// The moment the tests treat as now.
    /// </summary>
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Builds an authorization.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="reusable">Whether Paystack allows a repeat charge.</param>
    /// <param name="channel">The channel.</param>
    /// <param name="month">The expiry month.</param>
    /// <param name="year">The expiry year.</param>
    /// <returns>The authorization.</returns>
    private static PaystackAuthorization Make(
        string? code = "AUTH_abc", bool reusable = true, PaystackChannel? channel = PaystackChannel.Card, int month = 12, int year = 2030)
    {
        return new PaystackAuthorization(code, reusable, channel, "visa", "4081", month, year);
    }

    /// <summary>
    /// A reusable, unexpired card with a well formed code can be charged, and a card is good through its last month.
    /// </summary>
    [Fact]
    public void IsChargeable_ReusableUnexpiredCard_IsTrue()
    {
        Assert.True(Make().IsChargeable(Now));
        Assert.True(Make(month: 6, year: 2026).IsChargeable(Now));
    }

    /// <summary>
    /// Anything that is not a reusable card, a bad code or an expired card cannot be charged.
    /// </summary>
    [Fact]
    public void IsChargeable_NotReusableNotACardBadCodeOrExpired_IsFalse()
    {
        Assert.False(Make(reusable: false).IsChargeable(Now));
        Assert.False(Make(channel: PaystackChannel.Bank).IsChargeable(Now));
        Assert.False(Make(channel: null).IsChargeable(Now));
        Assert.False(Make(code: "xyz").IsChargeable(Now));
        Assert.False(Make(code: null).IsChargeable(Now));
        Assert.False(Make(month: 5, year: 2026).IsChargeable(Now));
        Assert.False(Make(month: 12, year: 2025).IsChargeable(Now));
    }
}
