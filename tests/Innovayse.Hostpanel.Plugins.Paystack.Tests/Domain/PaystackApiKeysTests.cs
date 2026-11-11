using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The check that a secret key belongs to the mode it is used in.
/// </summary>
public sealed class PaystackApiKeysTests
{
    /// <summary>
    /// A test key suits the test mode.
    /// </summary>
    [Fact]
    public void Suits_TestKeyInTestMode_IsTrue()
    {
        Assert.True(PaystackApiKeys.Suits(PaystackMode.Test, "sk_test_abc"));
    }

    /// <summary>
    /// A live key suits the live mode.
    /// </summary>
    [Fact]
    public void Suits_LiveKeyInLiveMode_IsTrue()
    {
        Assert.True(PaystackApiKeys.Suits(PaystackMode.Live, "sk_live_abc"));
    }

    /// <summary>
    /// A live key is refused in the test mode, so real money is never reached by a wrong mode.
    /// </summary>
    [Fact]
    public void Suits_LiveKeyInTestMode_IsFalse()
    {
        Assert.False(PaystackApiKeys.Suits(PaystackMode.Test, "sk_live_abc"));
    }

    /// <summary>
    /// A test key is refused in the live mode.
    /// </summary>
    [Fact]
    public void Suits_TestKeyInLiveMode_IsFalse()
    {
        Assert.False(PaystackApiKeys.Suits(PaystackMode.Live, "sk_test_abc"));
    }

    /// <summary>
    /// A public key, a key with no prefix and a key that only contains a prefix are refused in both modes.
    /// </summary>
    /// <param name="apiKey">The key.</param>
    [Theory]
    [InlineData("pk_test_abc")]
    [InlineData("pk_live_abc")]
    [InlineData("abc")]
    [InlineData("x_sk_test_abc")]
    [InlineData("SK_TEST_abc")]
    public void Suits_KeyOfUnknownKind_IsFalseInBothModes(string apiKey)
    {
        Assert.False(PaystackApiKeys.Suits(PaystackMode.Test, apiKey));
        Assert.False(PaystackApiKeys.Suits(PaystackMode.Live, apiKey));
    }

    /// <summary>
    /// A mode that is not defined suits no key.
    /// </summary>
    [Fact]
    public void Suits_UndefinedMode_IsFalse()
    {
        Assert.False(PaystackApiKeys.Suits((PaystackMode)0, "sk_test_abc"));
    }
}
