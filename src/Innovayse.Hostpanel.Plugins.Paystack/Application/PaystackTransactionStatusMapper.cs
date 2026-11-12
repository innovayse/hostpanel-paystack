using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application;

/// <summary>
/// Turns what Paystack says about a transaction into the status the host understands. Every status handed to the host
/// is built here.
/// </summary>
internal static class PaystackTransactionStatusMapper
{
    /// <summary>
    /// Maps a transaction. <c>success</c> is paid only when <see cref="TrustedAmount"/> accepts the answer, so a
    /// payment is never credited without a known amount and currency; otherwise it is pending. Every other status, a
    /// failed or abandoned attempt included, and every status Paystack adds later is pending: the host keeps waiting
    /// and credits nothing, and only a reference Paystack does not know is a final answer.
    /// </summary>
    /// <param name="transaction">The transaction as Paystack reports it.</param>
    /// <param name="requestedReference">The transaction reference the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <returns>The status for the host, and whether a successful answer was kept pending.</returns>
    public static PaystackStatusReading Map(
        PaystackTransaction transaction, string requestedReference, PaystackCurrency currency)
    {
        var raw = transaction.Status.ToString();
        if (!IsSuccessful(transaction))
        {
            return new PaystackStatusReading(Status(GatewayPaymentState.Pending, raw));
        }

        if (TrustedAmount(transaction, requestedReference, currency) is not { } amount)
        {
            return new PaystackStatusReading(Status(GatewayPaymentState.Pending, raw), PaidAnswerUnusable: true);
        }

        var paid = new GatewayPaymentStatus(
            GatewayPaymentState.Paid, transaction.Reference, raw, amount, currency.Numeric);
        return new PaystackStatusReading(paid);
    }

    /// <summary>
    /// Maps a transaction Paystack does not know: the session is treated as declined, like one that never completed.
    /// </summary>
    /// <returns>The declined status.</returns>
    public static GatewayPaymentStatus NotFound()
    {
        return Status(GatewayPaymentState.Declined, null);
    }

    /// <summary>
    /// Tells whether Paystack calls a transaction successful, which is what a refund needs.
    /// </summary>
    /// <param name="transaction">The transaction as Paystack reports it.</param>
    /// <returns><see langword="true"/> for the <c>success</c> status.</returns>
    public static bool IsSuccessful(PaystackTransaction transaction)
    {
        return transaction.Status == PaystackTransactionStatus.Success;
    }

    /// <summary>
    /// Decides whether a successful answer can be trusted as a payment: the reference equals the requested one, the
    /// currency is exactly the configured one (letter case included) and the amount is a positive whole number of minor
    /// units. This is the one place that decides it.
    /// </summary>
    /// <param name="transaction">The transaction Paystack calls successful.</param>
    /// <param name="requestedReference">The transaction reference the host asked about.</param>
    /// <param name="currency">The currency this plugin is configured to charge in.</param>
    /// <returns>The amount in minor units when the answer is trusted, otherwise <see langword="null"/>.</returns>
    private static long? TrustedAmount(
        PaystackTransaction transaction, string requestedReference, PaystackCurrency currency)
    {
        var amount = PaystackAmounts.ToMinor(transaction.Amount);
        var trusted = transaction.IsFor(requestedReference)
            && string.Equals(transaction.Currency, currency.Alpha, StringComparison.Ordinal)
            && amount is > 0;
        return trusted ? amount : null;
    }

    /// <summary>
    /// Builds a status that hands the host no transaction reference and no amount.
    /// </summary>
    /// <param name="state">The state for the host.</param>
    /// <param name="rawStatus">
    /// The name of the status as the plugin reads it, for diagnostics; never Paystack's own text.
    /// </param>
    /// <returns>The status.</returns>
    private static GatewayPaymentStatus Status(GatewayPaymentState state, string? rawStatus)
    {
        return new GatewayPaymentStatus(state, null, rawStatus);
    }
}
