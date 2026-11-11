using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;

/// <summary>
/// A call to Paystack failed: Paystack refused it, answered with something unreadable, did not answer, or the refund
/// did not happen. The message names the operation, the kind of failure, the HTTP status and Paystack's error code, and
/// nothing else: no response body, no credential and no payer data.
/// </summary>
internal sealed class PaystackApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done, for example <c>verify transaction</c>.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero when there was none.</param>
    /// <param name="errorCode">Paystack's error code, or <see langword="null"/> when it gave none.</param>
    /// <param name="innerException">The exception that caused the failure, if any.</param>
    public PaystackApiException(
        string operation,
        PaystackFailureKind kind,
        int httpStatus = 0,
        string? errorCode = null,
        Exception? innerException = null)
        : base(BuildMessage(operation, kind, httpStatus, errorCode), innerException)
    {
        Kind = kind;
        HttpStatus = httpStatus;
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Gets why the call failed.
    /// </summary>
    public PaystackFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status, or zero when there was none.
    /// </summary>
    public int HttpStatus { get; }

    /// <summary>
    /// Gets Paystack's error code (for example <c>invalid_Key</c>), or <see langword="null"/>.
    /// </summary>
    public string? ErrorCode { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="httpStatus">The HTTP status, or zero.</param>
    /// <param name="errorCode">Paystack's error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    private static string BuildMessage(string operation, PaystackFailureKind kind, int httpStatus, string? errorCode)
    {
        var reason = kind switch
        {
            PaystackFailureKind.Transport => "no usable response",
            PaystackFailureKind.Refused or PaystackFailureKind.NotFound => $"HTTP {httpStatus}",
            PaystackFailureKind.UnreadableAnswer => "unreadable answer",
            PaystackFailureKind.IncompleteRefundList => "the refund list is incomplete",
            PaystackFailureKind.RefundNotDone => "the refund was not made",
            _ => "unknown failure",
        };
        var code = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        return $"Paystack {operation} failed: {reason}{code}.";
    }
}
