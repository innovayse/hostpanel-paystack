using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// Finding the refund a repeated request stands for, by the host refund id written into the merchant note.
/// </summary>
public sealed class PaystackRefundLedgerTests
{
    /// <summary>
    /// The note of a refund with an id names the id.
    /// </summary>
    [Fact]
    public void NoteFor_RefundId_NamesTheId()
    {
        Assert.Equal("Hostpanel refund, reference refund-1", PaystackRefundLedger.NoteFor("refund-1"));
    }

    /// <summary>
    /// The note of a refund with no id carries no reference.
    /// </summary>
    [Fact]
    public void NoteFor_NoRefundId_HasNoReference()
    {
        Assert.Equal("Hostpanel refund", PaystackRefundLedger.NoteFor(null));
    }

    /// <summary>
    /// An empty or white space refund id is refused, because only null means there is none.
    /// </summary>
    /// <param name="refundId">The refund id.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void NoteFor_BlankRefundId_Throws(string refundId)
    {
        Assert.Throws<ArgumentException>(() => PaystackRefundLedger.NoteFor(refundId));
    }

    /// <summary>
    /// A refund stands while it is pending, processing or processed, and never otherwise.
    /// </summary>
    /// <param name="status">The status word, or <see langword="null"/>.</param>
    /// <param name="expected">Whether the refund stands.</param>
    [Theory]
    [InlineData("pending", true)]
    [InlineData("processing", true)]
    [InlineData("processed", true)]
    [InlineData("failed", false)]
    [InlineData("needs-attention", false)]
    [InlineData("something_new", false)]
    [InlineData(null, false)]
    public void Counts_Status_DecidesWhetherTheRefundStands(string? status, bool expected)
    {
        Assert.Equal(expected, PaystackRefundLedger.Counts(new PaystackRefund("1", status, null)));
    }

    /// <summary>
    /// The newest refund whose note names the refund id is found.
    /// </summary>
    [Fact]
    public void FindEarlier_NoteMatches_ReturnsTheNewest()
    {
        var note = PaystackRefundLedger.NoteFor("refund-1");
        var refunds = new[]
        {
            new PaystackRefund("1", "processed", note),
            new PaystackRefund("2", "processed", PaystackRefundLedger.NoteFor("refund-2")),
            new PaystackRefund("3", "pending", note),
        };

        Assert.Equal("3", PaystackRefundLedger.FindEarlier(refunds, "refund-1")?.Id);
    }

    /// <summary>
    /// A refund whose note is not exactly the host's, such as one made by hand, is never taken for it.
    /// </summary>
    /// <param name="note">The merchant note of the other refund, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("Refund made by hand")]
    [InlineData("Hostpanel refund")]
    [InlineData("Hostpanel refund, reference refund-10")]
    [InlineData("Hostpanel refund, reference refund-1 ")]
    [InlineData(null)]
    public void FindEarlier_OtherNote_ReturnsNull(string? note)
    {
        var refunds = new[] { new PaystackRefund("1", "processed", note) };

        Assert.Null(PaystackRefundLedger.FindEarlier(refunds, "refund-1"));
    }

    /// <summary>
    /// A refund that failed moved no money, so it is skipped and a new one can be made.
    /// </summary>
    [Fact]
    public void FindEarlier_FailedRefund_IsSkipped()
    {
        var refunds = new[] { new PaystackRefund("1", "failed", PaystackRefundLedger.NoteFor("refund-1")) };

        Assert.Null(PaystackRefundLedger.FindEarlier(refunds, "refund-1"));
    }

    /// <summary>
    /// A refund whose outcome is not certain is returned, so the caller can refuse instead of refunding twice.
    /// </summary>
    /// <param name="status">The status word, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("needs-attention")]
    [InlineData("something_new")]
    [InlineData(null)]
    public void FindEarlier_UncertainRefund_IsReturned(string? status)
    {
        var refunds = new[] { new PaystackRefund("1", status, PaystackRefundLedger.NoteFor("refund-1")) };

        Assert.Equal("1", PaystackRefundLedger.FindEarlier(refunds, "refund-1")?.Id);
    }

    /// <summary>
    /// With no refunds there is nothing earlier.
    /// </summary>
    [Fact]
    public void FindEarlier_NoRefunds_ReturnsNull()
    {
        Assert.Null(PaystackRefundLedger.FindEarlier([], "refund-1"));
    }
}
