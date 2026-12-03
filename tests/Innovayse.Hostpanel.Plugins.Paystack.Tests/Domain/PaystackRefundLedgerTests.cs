using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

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
    /// <param name="status">The name of the status of the refund.</param>
    /// <param name="expected">Whether the refund stands.</param>
    [Theory]
    [InlineData(nameof(PaystackRefundStatus.Pending), true)]
    [InlineData(nameof(PaystackRefundStatus.Processing), true)]
    [InlineData(nameof(PaystackRefundStatus.Processed), true)]
    [InlineData(nameof(PaystackRefundStatus.Failed), false)]
    [InlineData(nameof(PaystackRefundStatus.NeedsAttention), false)]
    [InlineData(nameof(PaystackRefundStatus.Unknown), false)]
    public void Counts_Status_DecidesWhetherTheRefundStands(string status, bool expected)
    {
        var refund = new PaystackRefund("1", Enum.Parse<PaystackRefundStatus>(status), null);

        Assert.Equal(expected, PaystackRefundLedger.Counts(refund));
    }

    /// <summary>
    /// The refund whose note names the refund id is found.
    /// </summary>
    [Fact]
    public void FindEarlier_NoteMatches_ReturnsThatRefund()
    {
        var refunds = new[]
        {
            new PaystackRefund("1", PaystackRefundStatus.Processed, PaystackRefundLedger.NoteFor("refund-2")),
            new PaystackRefund("2", PaystackRefundStatus.Pending, PaystackRefundLedger.NoteFor("refund-1")),
        };

        Assert.Equal("2", PaystackRefundLedger.FindEarlier(refunds, "refund-1")?.Id);
    }

    /// <summary>
    /// With several refunds under the same refund id, the one that stands is found whichever way the list is ordered,
    /// because the plugin does not rely on any order of the list.
    /// </summary>
    /// <param name="standingFirst">Whether the refund that stands comes first in the list.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FindEarlier_StandingAndUncertainRefund_PrefersTheOneThatStandsInEitherOrder(bool standingFirst)
    {
        var note = PaystackRefundLedger.NoteFor("refund-1");
        var standing = new PaystackRefund("1", PaystackRefundStatus.Processed, note);
        var uncertain = new PaystackRefund("2", PaystackRefundStatus.NeedsAttention, note);
        var refunds = standingFirst ? new[] { standing, uncertain } : new[] { uncertain, standing };

        Assert.Equal("1", PaystackRefundLedger.FindEarlier(refunds, "refund-1")?.Id);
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
        var refunds = new[] { new PaystackRefund("1", PaystackRefundStatus.Processed, note) };

        Assert.Null(PaystackRefundLedger.FindEarlier(refunds, "refund-1"));
    }

    /// <summary>
    /// A refund that failed moved no money, so it is skipped and a new one can be made.
    /// </summary>
    [Fact]
    public void FindEarlier_FailedRefund_IsSkipped()
    {
        var note = PaystackRefundLedger.NoteFor("refund-1");
        var refunds = new[] { new PaystackRefund("1", PaystackRefundStatus.Failed, note) };

        Assert.Null(PaystackRefundLedger.FindEarlier(refunds, "refund-1"));
    }

    /// <summary>
    /// A refund whose outcome is not certain is returned, so the caller can refuse instead of refunding twice.
    /// </summary>
    /// <param name="status">The name of the status of the refund.</param>
    [Theory]
    [InlineData(nameof(PaystackRefundStatus.NeedsAttention))]
    [InlineData(nameof(PaystackRefundStatus.Unknown))]
    public void FindEarlier_UncertainRefund_IsReturned(string status)
    {
        var note = PaystackRefundLedger.NoteFor("refund-1");
        var refunds = new[] { new PaystackRefund("1", Enum.Parse<PaystackRefundStatus>(status), note) };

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

    /// <summary>
    /// A reversed refund moved no money, so it does not count as standing and a retry skips it.
    /// </summary>
    [Fact]
    public void FindEarlier_ReversedRefund_IsSkipped()
    {
        var note = PaystackRefundLedger.NoteFor("refund-1");
        var refunds = new[] { new PaystackRefund("1", PaystackRefundStatus.Reversed, note) };

        Assert.False(PaystackRefundLedger.Counts(refunds[0]));
        Assert.True(PaystackRefundLedger.DidNotStand(refunds[0]));
        Assert.Null(PaystackRefundLedger.FindEarlier(refunds, "refund-1"));
    }
}
