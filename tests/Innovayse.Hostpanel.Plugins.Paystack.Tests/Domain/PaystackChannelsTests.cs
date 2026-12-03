using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The channels the operator may list and the currencies each one works in.
/// </summary>
public sealed class PaystackChannelsTests
{
    /// <summary>
    /// The words are read in any letter case with spaces around them, each channel once, in the order written.
    /// </summary>
    [Fact]
    public void Parse_WordsInAnyCase_ReturnsEachChannelOnceInOrder()
    {
        var channels = PaystackChannels.Parse(" Card, USSD ,card,mobile_money");

        Assert.Equal(
            new[] { PaystackChannel.Card, PaystackChannel.Ussd, PaystackChannel.MobileMoney }, channels.ToArray());
    }

    /// <summary>
    /// A setting with nothing in it means no choice.
    /// </summary>
    /// <param name="setting">The setting.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  , ,")]
    public void Parse_NothingListed_IsEmpty(string? setting)
    {
        Assert.Empty(PaystackChannels.Parse(setting));
    }

    /// <summary>
    /// A word that is not a channel is refused instead of being sent to Paystack.
    /// </summary>
    [Fact]
    public void Parse_UnknownWord_Throws()
    {
        Assert.Throws<FormatException>(() => PaystackChannels.Parse("card,cheque"));
    }

    /// <summary>
    /// Only the channels that work in the currency of the payment are kept.
    /// </summary>
    /// <param name="alpha">The currency.</param>
    /// <param name="expected">The channels that remain, in the order listed.</param>
    [Theory]
    [InlineData("NGN", "card,bank,ussd,qr,bank_transfer")]
    [InlineData("GHS", "card,mobile_money")]
    [InlineData("KES", "card,mobile_money")]
    [InlineData("ZAR", "card,eft,capitec_pay,payattitude")]
    [InlineData("USD", "card")]
    public void ForCurrency_AllChannels_KeepsTheOnesThatWorkInTheCurrency(string alpha, string expected)
    {
        var all = PaystackChannels.Parse(
            "card,bank,ussd,qr,bank_transfer,mobile_money,eft,capitec_pay,payattitude");
        var currency = PaystackCurrencies.FromAlpha(alpha)!;

        var kept = PaystackChannels.ForCurrency(all, currency).Select(PaystackChannels.WireWord);

        Assert.Equal(expected.Split(','), kept.ToArray());
    }

    /// <summary>
    /// When no listed channel works in the currency, nothing is left, so the plugin sends no list at all.
    /// </summary>
    [Fact]
    public void ForCurrency_NoChannelWorks_IsEmpty()
    {
        var only = PaystackChannels.Parse("mobile_money");

        Assert.Empty(PaystackChannels.ForCurrency(only, PaystackCurrencies.FromAlpha("NGN")!));
    }

    /// <summary>
    /// Every channel has a wire word that reads back as the same channel.
    /// </summary>
    [Fact]
    public void WireWord_EveryChannel_ReadsBackAsTheSameChannel()
    {
        foreach (var channel in Enum.GetValues<PaystackChannel>())
        {
            Assert.Equal(channel, PaystackChannels.FromWord(PaystackChannels.WireWord(channel)));
        }
    }
}
