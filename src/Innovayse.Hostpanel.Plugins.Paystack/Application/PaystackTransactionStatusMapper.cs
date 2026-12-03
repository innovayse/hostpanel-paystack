using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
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
    /// <param name="accepted">The currencies this plugin is configured to charge in.</param>
    /// <param name="now">The current time, from the injected clock, to tell whether a saved card has expired.</param>
    /// <returns>The status for the host, and whether a successful answer was kept pending.</returns>
    public static PaystackStatusReading Map(
        PaystackTransaction transaction,
        string requestedReference,
        IReadOnlyList<PaystackCurrency> accepted,
        DateTimeOffset now)
    {
        var raw = transaction.Status.ToString();
        if (!IsSuccessful(transaction))
        {
            return new PaystackStatusReading(Status(GatewayPaymentState.Pending, raw));
        }

        var trusted = TrustedAmount(transaction, requestedReference, accepted);
        if (trusted is null)
        {
            return new PaystackStatusReading(Status(GatewayPaymentState.Pending, raw), PaidAnswerUnusable: true);
        }

        var paid = new GatewayPaymentStatus(
            GatewayPaymentState.Paid, transaction.Reference, raw, trusted.Value.Amount, trusted.Value.Currency.Numeric)
        {
            SavedMethod = SavedMethodOf(transaction, now),
        };
        return new PaystackStatusReading(paid);
    }

    /// <summary>
    /// Builds the method a payment stored, only when the payer asked to keep it for a customer, Paystack recorded the
    /// payment for that same customer, and the authorization can be charged again. Anything else stores nothing, which
    /// is never a failure of the payment.
    /// </summary>
    /// <param name="transaction">The paid transaction.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The stored method, or <see langword="null"/> when the payment stored none.</returns>
    private static SavedMethod? SavedMethodOf(PaystackTransaction transaction, DateTimeOffset now)
    {
        if (!PaystackIdentifiers.IsCustomerCode(transaction.SaveForCustomer)
            || !string.Equals(transaction.CustomerCode, transaction.SaveForCustomer, StringComparison.Ordinal)
            || transaction.Authorization is not { } authorization
            || !authorization.IsChargeable(now))
        {
            return null;
        }

        return new SavedMethod(
            authorization.Code!,
            authorization.Brand,
            authorization.Last4,
            authorization.ExpiryMonth,
            authorization.ExpiryYear,
            false);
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
    /// currency is exactly a configured one (letter case included) and the amount is a positive whole number of minor
    /// units. This is the one place that decides it.
    /// </summary>
    /// <param name="transaction">The transaction Paystack calls successful.</param>
    /// <param name="requestedReference">The transaction reference the host asked about.</param>
    /// <param name="accepted">The currencies this plugin is configured to charge in.</param>
    /// <returns>
    /// The amount in minor units and the currency when the answer is trusted, otherwise <see langword="null"/>.
    /// </returns>
    private static (long Amount, PaystackCurrency Currency)? TrustedAmount(
        PaystackTransaction transaction, string requestedReference, IReadOnlyList<PaystackCurrency> accepted)
    {
        var amount = PaystackAmounts.ToMinor(transaction.Amount);
        var currency = accepted.FirstOrDefault(
            c => string.Equals(transaction.Currency, c.Alpha, StringComparison.Ordinal));
        return transaction.IsFor(requestedReference) && currency is not null && amount is > 0
            ? (amount.Value, currency)
            : null;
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
