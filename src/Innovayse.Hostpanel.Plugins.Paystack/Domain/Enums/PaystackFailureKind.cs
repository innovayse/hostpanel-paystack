namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// Why a call to Paystack failed, so a caller can tell a refusal from a rate limit, an outage, an unknown resource, a
/// redirect and an unreadable answer, and so decide whether to ask again. Values start at 1.
/// </summary>
internal enum PaystackFailureKind
{
    /// <summary>
    /// The call got no usable response: a timeout or a broken connection.
    /// </summary>
    Transport = 1,

    /// <summary>
    /// Paystack refused the call with a client failure status other than the ones below; asking again unchanged will
    /// not help.
    /// </summary>
    Refused = 2,

    /// <summary>
    /// Paystack answered that it does not know the resource, so the call can never succeed as asked.
    /// </summary>
    NotFound = 3,

    /// <summary>
    /// Paystack answered with success, but the answer is not the JSON the call promises, or is larger than the plugin
    /// reads.
    /// </summary>
    UnreadableAnswer = 4,

    /// <summary>
    /// The refund list may hold more entries than it shows, so it is incomplete and a retried refund cannot be told
    /// from a new one.
    /// </summary>
    IncompleteRefundList = 5,

    /// <summary>
    /// Paystack answered that too many calls were made; asking again later may work.
    /// </summary>
    RateLimited = 6,

    /// <summary>
    /// Paystack answered with a server failure status; asking again later may work.
    /// </summary>
    ServerError = 7,

    /// <summary>
    /// The answer was a redirect, or came from another address than the one called, so it is not Paystack's API
    /// answering.
    /// </summary>
    Redirected = 8,
}
