using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application.Exceptions;

/// <summary>
/// A refund did not happen, or cannot be confirmed: Paystack accepted the call, or holds an earlier refund under the
/// same refund id, but the refund is not in a state that moves money back, or it has no id the host could keep. The
/// gateway raises it itself, so it is not a vendor transport fault. The message names the status the plugin read and
/// nothing Paystack wrote.
/// </summary>
internal sealed class PaystackRefundNotDoneException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="status">The status of the refund as the plugin reads it.</param>
    public PaystackRefundNotDoneException(PaystackRefundStatus status)
        : base($"Paystack refund was not confirmed: its status is {status}.")
    {
        Status = status;
    }

    /// <summary>
    /// Gets the status of the refund as the plugin reads it.
    /// </summary>
    public PaystackRefundStatus Status { get; }
}
