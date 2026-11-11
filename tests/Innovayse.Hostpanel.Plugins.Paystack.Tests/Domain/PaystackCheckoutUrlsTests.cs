using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The check on the checkout address Paystack returns before the payer is sent to it.
/// </summary>
public sealed class PaystackCheckoutUrlsTests
{
    /// <summary>
    /// An https address on Paystack's own domain or a subdomain of it is accepted, in any letter case.
    /// </summary>
    /// <param name="url">The address.</param>
    [Theory]
    [InlineData("https://checkout.paystack.com/0peioxfhpn")]
    [InlineData("https://paystack.com/pay/abc")]
    [InlineData("https://CHECKOUT.PAYSTACK.COM/abc")]
    public void IsPaystack_HttpsAddressOnPaystack_IsTrue(string url)
    {
        Assert.True(PaystackCheckoutUrls.IsPaystack(url));
    }

    /// <summary>
    /// A missing address, a relative one, a plain http one, one on another host that only looks like Paystack's, one
    /// with credentials and one on another port are all refused.
    /// </summary>
    /// <param name="url">The address, or <see langword="null"/>.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relative/path")]
    [InlineData("http://checkout.paystack.com/abc")]
    [InlineData("https://checkout.paystack.com.evil.example/abc")]
    [InlineData("https://evilpaystack.com/abc")]
    [InlineData("https://paystack.com@evil.example/abc")]
    [InlineData("https://user:secret@checkout.paystack.com/abc")]
    [InlineData("https://checkout.paystack.com:8443/abc")]
    public void IsPaystack_AnyOtherAddress_IsFalse(string? url)
    {
        Assert.False(PaystackCheckoutUrls.IsPaystack(url));
    }
}
