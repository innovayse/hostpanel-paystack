namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// The status of a refund as this plugin reads it, parsed once from Paystack's word by
/// <see cref="PaystackStatusWords"/>. Only <see cref="Pending"/>, <see cref="Processing"/> and <see cref="Processed"/>
/// stand; <see cref="Failed"/> and <see cref="Reversed"/> moved no money and every other member is a refund whose outcome is not certain. The
/// member names are what a log line shows, so a vendor word never reaches a log. Values start at 1.
/// </summary>
internal enum PaystackRefundStatus
{
    /// <summary>
    /// Any word the plugin does not know; treated as a refund whose outcome is not certain.
    /// </summary>
    Unknown = 1,

    /// <summary>
    /// Paystack accepted the refund and has not started it.
    /// </summary>
    Pending = 2,

    /// <summary>
    /// Paystack is moving the money back.
    /// </summary>
    Processing = 3,

    /// <summary>
    /// The money went back to the payer.
    /// </summary>
    Processed = 4,

    /// <summary>
    /// The refund failed and no money moved.
    /// </summary>
    Failed = 5,

    /// <summary>
    /// The refund cannot go on until the merchant acts; its outcome is not certain.
    /// </summary>
    NeedsAttention = 6,

    /// <summary>
    /// The refund was taken back, so the money did not reach the payer; like a failed refund it moved no money.
    /// </summary>
    Reversed = 7,
}
