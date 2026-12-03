using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Reads the status words Paystack writes into this plugin's enums. A word is matched exactly, as written here: the
/// same letters in the same case with nothing added, so a word that only looks like a known one (another letter case,
/// stray spaces, other separators) is not that word. Every other word, including one Paystack adds later, reads as the
/// unknown member and so can never count as a payment or as a refund that stands.
/// </summary>
internal static class PaystackStatusWords
{
    /// <summary>
    /// The word for a transaction the payer paid.
    /// </summary>
    public const string SuccessWord = "success";

    /// <summary>
    /// The word for a transaction whose last attempt failed.
    /// </summary>
    public const string FailedWord = "failed";

    /// <summary>
    /// The word for a transaction the payer left without paying.
    /// </summary>
    public const string AbandonedWord = "abandoned";

    /// <summary>
    /// The word for a transaction with a payment under way on the checkout.
    /// </summary>
    public const string OngoingWord = "ongoing";

    /// <summary>
    /// The word for a transaction or a refund that waits to be taken further.
    /// </summary>
    public const string PendingWord = "pending";

    /// <summary>
    /// The word for a transaction or a refund Paystack is working on.
    /// </summary>
    public const string ProcessingWord = "processing";

    /// <summary>
    /// The word for a transaction that waits in a queue.
    /// </summary>
    public const string QueuedWord = "queued";

    /// <summary>
    /// The word for a transaction or a refund that was reversed.
    /// </summary>
    public const string ReversedWord = "reversed";

    /// <summary>
    /// The word for a refund whose money went back to the payer.
    /// </summary>
    public const string ProcessedWord = "processed";

    /// <summary>
    /// The word for a refund that needs the merchant's attention before it can go on.
    /// </summary>
    public const string NeedsAttentionWord = "needs-attention";

    /// <summary>
    /// Reads the status word of a transaction.
    /// </summary>
    /// <param name="word">The word as Paystack sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names exactly, or <see cref="PaystackTransactionStatus.Unknown"/>.</returns>
    public static PaystackTransactionStatus ToTransactionStatus(string? word)
    {
        return word switch
        {
            SuccessWord => PaystackTransactionStatus.Success,
            FailedWord => PaystackTransactionStatus.Failed,
            AbandonedWord => PaystackTransactionStatus.Abandoned,
            OngoingWord => PaystackTransactionStatus.Ongoing,
            PendingWord => PaystackTransactionStatus.Pending,
            ProcessingWord => PaystackTransactionStatus.Processing,
            QueuedWord => PaystackTransactionStatus.Queued,
            ReversedWord => PaystackTransactionStatus.Reversed,
            _ => PaystackTransactionStatus.Unknown,
        };
    }

    /// <summary>
    /// Reads the status word of a refund.
    /// </summary>
    /// <param name="word">The word as Paystack sent it; may be <see langword="null"/>.</param>
    /// <returns>The member the word names exactly, or <see cref="PaystackRefundStatus.Unknown"/>.</returns>
    public static PaystackRefundStatus ToRefundStatus(string? word)
    {
        return word switch
        {
            PendingWord => PaystackRefundStatus.Pending,
            ProcessingWord => PaystackRefundStatus.Processing,
            ProcessedWord => PaystackRefundStatus.Processed,
            FailedWord => PaystackRefundStatus.Failed,
            ReversedWord => PaystackRefundStatus.Reversed,
            NeedsAttentionWord => PaystackRefundStatus.NeedsAttention,
            _ => PaystackRefundStatus.Unknown,
        };
    }
}
