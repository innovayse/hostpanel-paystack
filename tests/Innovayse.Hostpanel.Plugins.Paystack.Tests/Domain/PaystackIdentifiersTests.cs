using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The identifiers Paystack hands out are accepted only in the shape this plugin expects.
/// </summary>
public sealed class PaystackIdentifiersTests
{
    /// <summary>
    /// A prefix followed by letters and digits is a code of that kind.
    /// </summary>
    [Fact]
    public void Codes_WellFormed_AreAccepted()
    {
        Assert.True(PaystackIdentifiers.IsCustomerCode("CUS_abc123"));
        Assert.True(PaystackIdentifiers.IsAuthorizationCode("AUTH_abc123"));
        Assert.True(PaystackIdentifiers.IsSplitCode("SPL_abc123"));
        Assert.True(PaystackIdentifiers.IsSubaccountCode("ACCT_abc123"));
    }

    /// <summary>
    /// A missing, empty, mis-prefixed, over-long or otherwise odd code is refused, so it can never reach a path or a
    /// store key.
    /// </summary>
    /// <param name="value">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("CUS_")]
    [InlineData("AUTH_abc123")]
    [InlineData("CUS_ab/c")]
    [InlineData("CUS_ab c")]
    [InlineData("CUS_..%2F")]
    public void IsCustomerCode_Malformed_IsRefused(string? value)
    {
        Assert.False(PaystackIdentifiers.IsCustomerCode(value));
    }

    /// <summary>
    /// A code longer than the plugin's limit is refused.
    /// </summary>
    [Fact]
    public void IsAuthorizationCode_TooLong_IsRefused()
    {
        Assert.False(PaystackIdentifiers.IsAuthorizationCode("AUTH_" + new string('a', 64)));
    }
}
