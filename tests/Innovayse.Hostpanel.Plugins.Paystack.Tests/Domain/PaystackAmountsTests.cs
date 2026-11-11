using System.Globalization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// Reading Paystack's amount: a whole positive number of minor units that fits, and nothing else.
/// </summary>
public sealed class PaystackAmountsTests
{
    /// <summary>
    /// Reads a decimal from text, because an attribute cannot carry a decimal.
    /// </summary>
    /// <param name="text">The number as invariant text, or <see langword="null"/> for no amount.</param>
    /// <returns>The number, or <see langword="null"/>.</returns>
    private static decimal? Parse(string? text)
    {
        return text is null ? null : decimal.Parse(text, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A whole positive amount is the same number of minor units, with no scaling.
    /// </summary>
    /// <param name="text">The amount as Paystack wrote it.</param>
    /// <param name="expected">The minor units the host expects.</param>
    [Theory]
    [InlineData("1", 1L)]
    [InlineData("1050000", 1050000L)]
    [InlineData("1050000.0", 1050000L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    public void ToMinor_WholePositiveAmount_ReturnsTheSameNumber(string text, long expected)
    {
        Assert.Equal(expected, PaystackAmounts.ToMinor(Parse(text)));
    }

    /// <summary>
    /// An amount that is missing, not positive, fractional or too large is not usable, and is never rounded or wrapped.
    /// </summary>
    /// <param name="text">The amount as Paystack wrote it, or <see langword="null"/> when it wrote none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("0.5")]
    [InlineData("1050.5")]
    [InlineData("9223372036854775808")]
    [InlineData("99999999999999999999")]
    public void ToMinor_UnusableAmount_ReturnsNull(string? text)
    {
        Assert.Null(PaystackAmounts.ToMinor(Parse(text)));
    }
}
