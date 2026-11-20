using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The cut of free text to the length sent to Paystack.
/// </summary>
public sealed class PaystackTextsTests
{
    /// <summary>
    /// A text that fits is returned unchanged.
    /// </summary>
    [Fact]
    public void Truncate_TextThatFits_IsReturnedUnchanged()
    {
        Assert.Equal("Hosting", PaystackTexts.Truncate("Hosting", 7));
    }

    /// <summary>
    /// A longer plain text is cut to exactly the limit.
    /// </summary>
    [Fact]
    public void Truncate_LongPlainText_IsCutToTheLimit()
    {
        Assert.Equal("Host", PaystackTexts.Truncate("Hosting", 4));
    }

    /// <summary>
    /// A surrogate pair that would be split by the limit is dropped whole, so the result is never an unpaired surrogate.
    /// </summary>
    [Fact]
    public void Truncate_SurrogatePairAtTheLimit_IsDroppedWhole()
    {
        var result = PaystackTexts.Truncate("ab\U0001F600cd", 3);

        Assert.Equal("ab", result);
        Assert.DoesNotContain(result, char.IsSurrogate);
    }

    /// <summary>
    /// A letter with a combining mark that would be split by the limit is dropped whole.
    /// </summary>
    [Fact]
    public void Truncate_CombiningMarkAtTheLimit_IsDroppedWhole()
    {
        Assert.Equal("ab", PaystackTexts.Truncate("abéd", 3));
    }
}
