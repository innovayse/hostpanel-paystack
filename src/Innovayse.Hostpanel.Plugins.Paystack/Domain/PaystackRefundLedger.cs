using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Reads the refunds Paystack already holds for a transaction. Paystack has no idempotency key for a refund, so the
/// host refund id is written into the merchant note of the refund and a retry finds its own refund by it, exactly. No
/// other refund is ever taken for it, so a refund made by hand in the Paystack dashboard is never mistaken for the
/// host's.
/// </summary>
internal static class PaystackRefundLedger
{
    /// <summary>
    /// The note of a refund that has no refund id.
    /// </summary>
    private const string Note = "Hostpanel refund";

    /// <summary>
    /// The text that follows <see cref="Note"/> before the refund id.
    /// </summary>
    private const string ReferenceLead = ", reference ";

    /// <summary>
    /// Writes the merchant note of a refund.
    /// </summary>
    /// <param name="refundId">
    /// The host stable refund id, or <see langword="null"/> for a refund that cannot be retried.
    /// </param>
    /// <returns>The note, naming the refund id when there is one.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="refundId"/> is empty or white space; only <see langword="null"/> means no refund id.
    /// </exception>
    public static string NoteFor(string? refundId)
    {
        if (refundId is null)
        {
            return Note;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);
        return Note + ReferenceLead + refundId;
    }

    /// <summary>
    /// Tells whether a refund stands: Paystack has accepted it, is moving the money or has moved it.
    /// </summary>
    /// <param name="refund">The refund.</param>
    /// <returns><see langword="true"/> when its money goes or went back to the payer.</returns>
    public static bool Counts(PaystackRefund refund)
    {
        return refund.Status
            is PaystackRefundStatus.Pending or PaystackRefundStatus.Processing or PaystackRefundStatus.Processed;
    }

    /// <summary>
    /// Tells whether a refund ended without moving money to the payer, so a retry may make a new one.
    /// </summary>
    /// <param name="refund">The refund.</param>
    /// <returns><see langword="true"/> for a failed or reversed refund.</returns>
    public static bool DidNotStand(PaystackRefund refund)
    {
        return refund.Status is PaystackRefundStatus.Failed or PaystackRefundStatus.Reversed;
    }

    /// <summary>
    /// Finds the earlier refund a repeated request stands for. A refund that failed or was reversed moved no money and is skipped; one
    /// whose outcome is not certain is returned, so the caller can refuse instead of refunding twice. The answer does
    /// not depend on the order of the list: a refund that stands is preferred to one whose outcome is not certain.
    /// </summary>
    /// <param name="refunds">Every refund of the transaction, in any order.</param>
    /// <param name="refundId">The host stable refund id of this refund.</param>
    /// <returns>
    /// A refund whose note names <paramref name="refundId"/> and that did not fail, or <see langword="null"/> when
    /// there is none.
    /// </returns>
    public static PaystackRefund? FindEarlier(IReadOnlyList<PaystackRefund> refunds, string refundId)
    {
        var note = NoteFor(refundId);
        var matches = refunds
            .Where(r => string.Equals(r.MerchantNote, note, StringComparison.Ordinal))
            .Where(r => !DidNotStand(r))
            .ToList();
        return matches.FirstOrDefault(Counts) ?? matches.FirstOrDefault();
    }
}
