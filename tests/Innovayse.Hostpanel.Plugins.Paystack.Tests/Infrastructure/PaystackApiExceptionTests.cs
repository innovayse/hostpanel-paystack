using System.Net;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Infrastructure;

/// <summary>
/// The failure of a call to Paystack: what its message says for each kind, and that an undefined kind is refused.
/// </summary>
public sealed class PaystackApiExceptionTests
{
    /// <summary>
    /// The message of each kind names the operation and the reason, with the status and the code where there are
    /// some.
    /// </summary>
    /// <param name="kind">The name of the failure kind.</param>
    /// <param name="expected">The message expected.</param>
    [Theory]
    [InlineData(nameof(PaystackFailureKind.Transport), "Paystack verify transaction failed: no usable response.")]
    [InlineData(nameof(PaystackFailureKind.Refused), "Paystack verify transaction failed: HTTP 429 slow_down.")]
    [InlineData(nameof(PaystackFailureKind.NotFound), "Paystack verify transaction failed: HTTP 429 slow_down.")]
    [InlineData(nameof(PaystackFailureKind.RateLimited), "Paystack verify transaction failed: HTTP 429 slow_down.")]
    [InlineData(nameof(PaystackFailureKind.ServerError), "Paystack verify transaction failed: HTTP 429 slow_down.")]
    [InlineData(nameof(PaystackFailureKind.UnreadableAnswer), "Paystack verify transaction failed: unreadable answer.")]
    [InlineData(
        nameof(PaystackFailureKind.IncompleteRefundList),
        "Paystack verify transaction failed: the refund list is incomplete.")]
    [InlineData(
        nameof(PaystackFailureKind.Redirected),
        "Paystack verify transaction failed: the answer was a redirect or came from another address.")]
    public void Message_Kind_NamesTheOperationAndTheReason(string kind, string expected)
    {
        var parsed = Enum.Parse<PaystackFailureKind>(kind);
        var code = parsed is PaystackFailureKind.Transport or PaystackFailureKind.UnreadableAnswer
            or PaystackFailureKind.IncompleteRefundList or PaystackFailureKind.Redirected
            ? null
            : "slow_down";
        HttpStatusCode? status = code is null ? null : HttpStatusCode.TooManyRequests;

        var ex = new PaystackApiException("verify transaction", parsed, status, code);

        Assert.Equal(expected, ex.Message);
        Assert.Equal(parsed, ex.Kind);
        Assert.Null(ex.InnerException);
    }

    /// <summary>
    /// A refusal that carries no status says so instead of printing a number.
    /// </summary>
    [Fact]
    public void Message_RefusedWithoutAStatus_SaysThereIsNone()
    {
        var ex = new PaystackApiException("verify transaction", PaystackFailureKind.Refused);

        Assert.Equal("Paystack verify transaction failed: no HTTP status.", ex.Message);
    }

    /// <summary>
    /// A kind that is not defined is refused instead of being given a reason that hides the mistake.
    /// </summary>
    [Fact]
    public void Constructor_UndefinedKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PaystackApiException("verify transaction", (PaystackFailureKind)99));
    }
}
