using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// How the two settings that share a payment are read.
/// </summary>
public sealed class PaystackSplitTests
{
    /// <summary>
    /// Empty settings share nothing.
    /// </summary>
    [Fact]
    public void Read_NothingSet_SharesNothing()
    {
        Assert.Same(PaystackSplit.None, PaystackSplit.Read(null, "  "));
    }

    /// <summary>
    /// A split code or a subaccount alone is read, trimmed.
    /// </summary>
    [Fact]
    public void Read_OneCode_IsKept()
    {
        Assert.Equal(new PaystackSplit("SPL_abc123", null), PaystackSplit.Read(" SPL_abc123 ", null));
        Assert.Equal(new PaystackSplit(null, "ACCT_abc123"), PaystackSplit.Read("", "ACCT_abc123"));
    }

    /// <summary>
    /// Both set, or a code that is not of its kind, is refused so a payment never goes to an account nobody named.
    /// </summary>
    /// <param name="split">The split code setting.</param>
    /// <param name="subaccount">The subaccount setting.</param>
    [Theory]
    [InlineData("SPL_abc123", "ACCT_abc123")]
    [InlineData("ACCT_abc123", null)]
    [InlineData(null, "SPL_abc123")]
    [InlineData("SPL_", null)]
    [InlineData("SPL_ab c", null)]
    [InlineData(null, "ACCT_a/../b")]
    public void Read_BothOrMalformed_Throws(string? split, string? subaccount)
    {
        Assert.Throws<FormatException>(() => PaystackSplit.Read(split, subaccount));
    }
}
