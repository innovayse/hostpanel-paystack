using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// Reading Paystack's status words into the plugin's enums: exactly the words as written, and nothing that merely looks
/// like one.
/// </summary>
public sealed class PaystackStatusWordsTests
{
    /// <summary>
    /// Every transaction word Paystack writes is read to its member.
    /// </summary>
    /// <param name="word">The word as Paystack writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("success", nameof(PaystackTransactionStatus.Success))]
    [InlineData("failed", nameof(PaystackTransactionStatus.Failed))]
    [InlineData("abandoned", nameof(PaystackTransactionStatus.Abandoned))]
    [InlineData("ongoing", nameof(PaystackTransactionStatus.Ongoing))]
    [InlineData("pending", nameof(PaystackTransactionStatus.Pending))]
    [InlineData("processing", nameof(PaystackTransactionStatus.Processing))]
    [InlineData("queued", nameof(PaystackTransactionStatus.Queued))]
    [InlineData("reversed", nameof(PaystackTransactionStatus.Reversed))]
    public void ToTransactionStatus_KnownWord_ReturnsTheMember(string word, string expected)
    {
        Assert.Equal(expected, PaystackStatusWords.ToTransactionStatus(word).ToString());
    }

    /// <summary>
    /// A word that only looks like a known one (another letter case, stray spaces, other separators, added letters) is
    /// not that word, so it can never read as a payment; neither can a number, an empty word or null.
    /// </summary>
    /// <param name="word">The word, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("SUCCESS")]
    [InlineData("Success")]
    [InlineData(" success")]
    [InlineData("success ")]
    [InlineData("s_u_c_c_e_s_s")]
    [InlineData("suc-cess")]
    [InlineData("success_")]
    [InlineData("successful")]
    [InlineData("2")]
    [InlineData("-")]
    [InlineData("_")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void ToTransactionStatus_OddSpelling_ReturnsTheUnknownMember(string? word)
    {
        Assert.Equal(PaystackTransactionStatus.Unknown, PaystackStatusWords.ToTransactionStatus(word));
    }

    /// <summary>
    /// A word that is not a transaction word, such as a refund word or one Paystack adds later, reads as unknown.
    /// </summary>
    /// <param name="word">The word.</param>
    [Theory]
    [InlineData("processed")]
    [InlineData("needs-attention")]
    [InlineData("something_new")]
    public void ToTransactionStatus_WordOfNoTransaction_ReturnsTheUnknownMember(string word)
    {
        Assert.Equal(PaystackTransactionStatus.Unknown, PaystackStatusWords.ToTransactionStatus(word));
    }

    /// <summary>
    /// Every refund word Paystack writes is read to its member.
    /// </summary>
    /// <param name="word">The word as Paystack writes it.</param>
    /// <param name="expected">The name of the member it names.</param>
    [Theory]
    [InlineData("pending", nameof(PaystackRefundStatus.Pending))]
    [InlineData("processing", nameof(PaystackRefundStatus.Processing))]
    [InlineData("processed", nameof(PaystackRefundStatus.Processed))]
    [InlineData("failed", nameof(PaystackRefundStatus.Failed))]
    [InlineData("needs-attention", nameof(PaystackRefundStatus.NeedsAttention))]
    public void ToRefundStatus_KnownWord_ReturnsTheMember(string word, string expected)
    {
        Assert.Equal(expected, PaystackStatusWords.ToRefundStatus(word).ToString());
    }

    /// <summary>
    /// A word that only looks like a known refund word, a number, an empty word, a word of no refund or null all read
    /// as unknown, so a status added later never reads as a refund that stands.
    /// </summary>
    /// <param name="word">The word, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("PROCESSED")]
    [InlineData("Processed")]
    [InlineData(" processed")]
    [InlineData("p_r_o_c_e_s_s_e_d")]
    [InlineData("needs_attention")]
    [InlineData("needsattention")]
    [InlineData("Needs-Attention")]
    [InlineData("success")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public void ToRefundStatus_OddSpelling_ReturnsTheUnknownMember(string? word)
    {
        Assert.Equal(PaystackRefundStatus.Unknown, PaystackStatusWords.ToRefundStatus(word));
    }

    /// <summary>
    /// A refund Paystack reversed is read as its own status, written exactly.
    /// </summary>
    [Fact]
    public void ToRefundStatus_ReversedWord_IsTheReversedStatus()
    {
        Assert.Equal(PaystackRefundStatus.Reversed, PaystackStatusWords.ToRefundStatus("reversed"));
        Assert.Equal(PaystackRefundStatus.Unknown, PaystackStatusWords.ToRefundStatus("Reversed"));
    }
}
