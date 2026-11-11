namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// The status of a refund as Paystack reports it. Paystack also uses <c>needs-attention</c>, which this plugin does not
/// rely on and reads as <see cref="PaystackRefundStatus.Unknown"/>. Read with <see cref="PaystackWire.Parse{TEnum}"/>.
/// Values start at 1.
/// </summary>
internal enum PaystackRefundStatus
{
    /// <summary>
    /// A status this plugin does not know; treated as a refund whose outcome is not certain.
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
}
