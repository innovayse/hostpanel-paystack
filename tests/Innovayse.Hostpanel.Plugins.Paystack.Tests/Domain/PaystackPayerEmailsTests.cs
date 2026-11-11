using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The check on the customer email sent to Paystack.
/// </summary>
public sealed class PaystackPayerEmailsTests
{
    /// <summary>
    /// A plain email address is valid.
    /// </summary>
    [Fact]
    public void IsValid_PlainAddress_IsTrue()
    {
        Assert.True(PaystackPayerEmails.IsValid("billing@example.com"));
    }

    /// <summary>
    /// A missing value, text that is not an address, an address with a display name or spaces around it and a list of
    /// addresses are all refused.
    /// </summary>
    /// <param name="email">The text, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("billing")]
    [InlineData("Billing <billing@example.com>")]
    [InlineData(" billing@example.com")]
    [InlineData("a@example.com, b@example.com")]
    public void IsValid_AnythingElse_IsFalse(string? email)
    {
        Assert.False(PaystackPayerEmails.IsValid(email));
    }
}
