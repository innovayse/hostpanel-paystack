namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// The status of a transaction as this plugin reads it, parsed once from Paystack's word by
/// <see cref="PaystackStatusWords"/>. Only <see cref="Success"/> is a payment. The member names are what the host
/// receives as the raw status, so a vendor word never reaches the host or a log. Values start at 1.
/// </summary>
internal enum PaystackTransactionStatus
{
    /// <summary>
    /// Any word the plugin does not know, including one Paystack adds later; never a payment.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The payer paid and Paystack took the money.
    /// </summary>
    Success = 2,

    /// <summary>
    /// The last attempt failed.
    /// </summary>
    Failed = 3,

    /// <summary>
    /// The payer left the checkout without paying.
    /// </summary>
    Abandoned = 4,

    /// <summary>
    /// A payment is under way on the checkout.
    /// </summary>
    Ongoing = 5,

    /// <summary>
    /// The payment is waiting to be taken further.
    /// </summary>
    Pending = 6,

    /// <summary>
    /// Paystack is working on the payment.
    /// </summary>
    Processing = 7,

    /// <summary>
    /// The payment waits in a queue.
    /// </summary>
    Queued = 8,

    /// <summary>
    /// The payment was reversed.
    /// </summary>
    Reversed = 9,
}
