using System.Text;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The check of the webhook signature: the HMAC SHA-512 of the raw body made with the secret key.
/// </summary>
public sealed class PaystackWebhookSignatureTests
{
    /// <summary>
    /// The body the tests sign.
    /// </summary>
    private static readonly string Body = PaystackWebhookSamples.Body();

    /// <summary>
    /// Turns a body into the bytes of a request.
    /// </summary>
    /// <param name="text">The body text.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>
    /// The signature an independent implementation gives for the body is accepted.
    /// </summary>
    [Fact]
    public void IsValid_TheSignatureOfTheBody_IsAccepted()
    {
        var signature = PaystackWebhookSamples.Sign(Body);

        Assert.Equal(PaystackWebhookSignature.HexLength, signature.Length);
        Assert.True(PaystackWebhookSignature.IsValid(Bytes(Body), signature, GatewayHarness.ApiKey));
    }

    /// <summary>
    /// A body changed by one byte no longer matches its signature.
    /// </summary>
    [Fact]
    public void IsValid_OneByteChanged_IsRefused()
    {
        var signature = PaystackWebhookSamples.Sign(Body);

        Assert.False(PaystackWebhookSignature.IsValid(Bytes(Body + " "), signature, GatewayHarness.ApiKey));
    }

    /// <summary>
    /// A signature made with another key is refused.
    /// </summary>
    [Fact]
    public void IsValid_AnotherKey_IsRefused()
    {
        var signature = PaystackWebhookSamples.Sign(Body, "sk_test_another-key");

        Assert.False(PaystackWebhookSignature.IsValid(Bytes(Body), signature, GatewayHarness.ApiKey));
    }

    /// <summary>
    /// A missing header, an empty one, the right digest in upper case, one that is too short and one with a prefix are
    /// all refused.
    /// </summary>
    /// <param name="variant">Which wrong signature to build.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("upper")]
    [InlineData("short")]
    [InlineData("prefixed")]
    public void IsValid_ABadHeader_IsRefused(string variant)
    {
        var signature = PaystackWebhookSamples.Sign(Body);
        var header = variant switch
        {
            "missing" => null,
            "empty" => string.Empty,
            "upper" => signature.ToUpperInvariant(),
            "short" => signature[..^1],
            _ => "sha512=" + signature,
        };

        Assert.False(PaystackWebhookSignature.IsValid(Bytes(Body), header, GatewayHarness.ApiKey));
    }
}
