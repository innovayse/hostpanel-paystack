namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// The status of a transaction as this plugin reads it. Paystack also reports <c>failed</c>, <c>abandoned</c>,
/// <c>ongoing</c>, <c>pending</c>, <c>processing</c>, <c>queued</c> and <c>reversed</c>; none of them is a payment, so
/// they all read as <see cref="PaystackTransactionStatus.Unknown"/>. Read with <see cref="PaystackWire.Parse{TEnum}"/>.
/// Values start at 1.
/// </summary>
internal enum PaystackTransactionStatus
{
    /// <summary>
    /// Any status other than <c>success</c>, including one Paystack adds later; never a payment.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// The payer paid and Paystack took the money.
    /// </summary>
    Success = 2,
}
