namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// Why a call to Paystack failed, so a caller can tell a refusal from an outage, an unknown resource, an unreadable
/// answer and a refund that did not happen. Values start at 1.
/// </summary>
internal enum PaystackFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout or a broken connection.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// Paystack answered with a failure status.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// Paystack answered that it does not know the resource, so the call can never succeed as asked.
    /// </summary>
    NotFound = 3,

    /// <summary>
    /// Paystack answered with success, but the answer is not the JSON the call promises.
    /// </summary>
    UnreadableAnswer = 4,

    /// <summary>
    /// The refund list may hold more entries than it shows, so it is incomplete and a retried refund cannot be told
    /// from a new one.
    /// </summary>
    IncompleteRefundList = 5,

    /// <summary>
    /// The refund call was accepted, or an earlier refund under the same id is on record, but the refund is not in a
    /// state that moves money back.
    /// </summary>
    RefundNotDone = 6,
}
