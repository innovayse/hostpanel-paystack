using System.Net;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;

/// <summary>
/// A call to Paystack failed: Paystack refused it, answered with something unreadable, did not answer or answered from
/// another address. The message names the operation, the kind of failure, the HTTP status and Paystack's bounded error
/// code, and nothing else: no response body, no credential and no payer data. It carries no inner exception, because
/// the text of a transport or parser fault can repeat what was sent or received.
/// </summary>
internal sealed class PaystackApiException : Exception
{
    /// <summary>
    /// Initializes the exception.
    /// </summary>
    /// <param name="operation">What was being done, for example <c>verify transaction</c>.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when there was none.</param>
    /// <param name="errorCode">
    /// Paystack's error code, already bounded to a short word of safe characters, or <see langword="null"/>.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined failure kind.</exception>
    public PaystackApiException(
        string operation, PaystackFailureKind kind, HttpStatusCode? status = null, string? errorCode = null)
        : base(BuildMessage(operation, kind, status, errorCode))
    {
        Kind = kind;
        HttpStatus = status;
    }

    /// <summary>
    /// Gets why the call failed; the gateway decides by it and never by the text of the message.
    /// </summary>
    public PaystackFailureKind Kind { get; }

    /// <summary>
    /// Gets the HTTP status of the failure answer, or <see langword="null"/> when there was none.
    /// </summary>
    public HttpStatusCode? HttpStatus { get; }

    /// <summary>
    /// Builds the message from the parts that are safe to show.
    /// </summary>
    /// <param name="operation">What was being done.</param>
    /// <param name="kind">Why the call failed.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="errorCode">Paystack's bounded error code, or <see langword="null"/>.</param>
    /// <returns>The message.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined failure kind.</exception>
    private static string BuildMessage(
        string operation, PaystackFailureKind kind, HttpStatusCode? status, string? errorCode)
    {
        var reason = kind switch
        {
            PaystackFailureKind.Transport => "no usable response",
            PaystackFailureKind.Refused or PaystackFailureKind.NotFound or PaystackFailureKind.RateLimited
                or PaystackFailureKind.ServerError => StatusText(status),
            PaystackFailureKind.UnreadableAnswer => "unreadable answer",
            PaystackFailureKind.IncompleteRefundList => "the refund list is incomplete",
            PaystackFailureKind.Redirected => "the answer was a redirect or came from another address",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The failure kind is not defined."),
        };
        var suffix = string.IsNullOrEmpty(errorCode) ? string.Empty : $" {errorCode}";
        return $"Paystack {operation} failed: {reason}{suffix}.";
    }

    /// <summary>
    /// Words the HTTP status of a failure answer.
    /// </summary>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <returns>The status as <c>HTTP 403</c>, or a text saying there is none.</returns>
    private static string StatusText(HttpStatusCode? status)
    {
        return status is null ? "no HTTP status" : $"HTTP {(int)status.Value}";
    }
}
