using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The reference of a payment, which is the host order number checked against what Paystack allows.
/// </summary>
public sealed class PaystackReferencesTests
{
    /// <summary>
    /// An order number made of the characters Paystack allows is the reference, unchanged.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("INV-1001")]
    [InlineData("inv.1001=a")]
    [InlineData("0")]
    public void ForPayment_AllowedCharacters_ReturnsTheOrderNumberUnchanged(string orderNumber)
    {
        Assert.Equal(orderNumber, PaystackReferences.ForPayment(orderNumber));
    }

    /// <summary>
    /// An order number of exactly the longest allowed length is accepted.
    /// </summary>
    [Fact]
    public void ForPayment_LongestAllowedLength_IsAccepted()
    {
        var orderNumber = new string('a', PaystackReferences.MaxLength);

        Assert.Equal(orderNumber, PaystackReferences.ForPayment(orderNumber));
    }

    /// <summary>
    /// An order number that is empty, too long or holds another character is refused, because Paystack would refuse the
    /// reference or read it differently.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    [Theory]
    [InlineData("")]
    [InlineData("INV 1001")]
    [InlineData("INV/1001")]
    [InlineData("INV_1001")]
    [InlineData("INV#1001")]
    [InlineData("INV-1001\n")]
    [InlineData("INV-\u00e9")]
    public void ForPayment_OtherCharacters_Throws(string orderNumber)
    {
        Assert.Throws<ArgumentException>(() => PaystackReferences.ForPayment(orderNumber));
    }

    /// <summary>
    /// <see cref="PaystackReferences.IsValid"/> agrees with <see cref="PaystackReferences.ForPayment"/>: it takes what
    /// that accepts and refuses what that refuses, without throwing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="expected">Whether it is a valid reference.</param>
    [Theory]
    [InlineData("INV-1001", true)]
    [InlineData("inv.1001=a", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("INV 1001", false)]
    [InlineData("INV_1001", false)]
    public void IsValid_Text_AgreesWithForPayment(string? text, bool expected)
    {
        Assert.Equal(expected, PaystackReferences.IsValid(text));
    }

    /// <summary>
    /// A text one character over the limit is not a valid reference, and one at the limit is.
    /// </summary>
    [Fact]
    public void IsValid_AroundTheLimit_AcceptsTheLimitOnly()
    {
        Assert.True(PaystackReferences.IsValid(new string('a', PaystackReferences.MaxLength)));
        Assert.False(PaystackReferences.IsValid(new string('a', PaystackReferences.MaxLength + 1)));
    }

    /// <summary>
    /// An order number longer than the limit is refused.
    /// </summary>
    [Fact]
    public void ForPayment_TooLong_Throws()
    {
        var orderNumber = new string('a', PaystackReferences.MaxLength + 1);

        Assert.Throws<ArgumentException>(() => PaystackReferences.ForPayment(orderNumber));
    }
}
