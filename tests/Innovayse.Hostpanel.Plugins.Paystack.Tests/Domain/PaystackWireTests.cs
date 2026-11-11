using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// Reading Paystack's status words into the plugin's enums.
/// </summary>
public sealed class PaystackWireTests
{
    /// <summary>
    /// A word that names a member is read to it, in any letter case.
    /// </summary>
    [Fact]
    public void Parse_KnownWord_ReturnsTheMember()
    {
        const PaystackTransactionStatus unknown = PaystackTransactionStatus.Unknown;

        Assert.Equal(PaystackTransactionStatus.Success, PaystackWire.Parse("success", unknown));
        Assert.Equal(PaystackTransactionStatus.Success, PaystackWire.Parse("SUCCESS", unknown));
        Assert.Equal(PaystackRefundStatus.Processed, PaystackWire.Parse("processed", PaystackRefundStatus.Unknown));
    }

    /// <summary>
    /// A word of Paystack that this plugin has no member for, a number, an empty word and null all answer the unknown
    /// member, so a status added later never reads as success.
    /// </summary>
    /// <param name="word">The word, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("reversed")]
    [InlineData("needs-attention")]
    [InlineData("2")]
    [InlineData("-")]
    [InlineData("")]
    [InlineData(null)]
    public void Parse_UnknownWord_ReturnsTheUnknownMember(string? word)
    {
        Assert.Equal(PaystackTransactionStatus.Unknown, PaystackWire.Parse(word, PaystackTransactionStatus.Unknown));
    }
}
