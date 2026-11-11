using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The currencies the plugin charges in and their numeric codes.
/// </summary>
public sealed class PaystackCurrenciesTests
{
    /// <summary>
    /// Each supported currency maps to its ISO 4217 numeric code, whatever the letter case of the setting.
    /// </summary>
    /// <param name="alpha">The alphabetic code.</param>
    /// <param name="numeric">The numeric code.</param>
    [Theory]
    [InlineData("NGN", "566")]
    [InlineData("ghs", "936")]
    [InlineData("ZAR", "710")]
    [InlineData("Kes", "404")]
    [InlineData("USD", "840")]
    public void FromAlpha_SupportedCurrency_ReturnsItsNumericCode(string alpha, string numeric)
    {
        Assert.Equal(numeric, PaystackCurrencies.FromAlpha(alpha)?.Numeric);
    }

    /// <summary>
    /// A currency the plugin does not charge in, or none, is not found.
    /// </summary>
    /// <param name="alpha">The alphabetic code, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("AMD")]
    [InlineData("XOF")]
    [InlineData("")]
    [InlineData(null)]
    public void FromAlpha_OtherCurrency_ReturnsNull(string? alpha)
    {
        Assert.Null(PaystackCurrencies.FromAlpha(alpha));
    }
}
