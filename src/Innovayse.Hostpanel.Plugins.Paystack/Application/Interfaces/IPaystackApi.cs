using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application.Interfaces;

/// <summary>
/// The calls this plugin makes to Paystack. The application layer depends on this port, never on the HTTP client behind
/// it.
/// </summary>
internal interface IPaystackApi
{
    /// <summary>
    /// Creates a transaction for one amount under a reference. Paystack answers with the transaction reference and the
    /// checkout address, and refuses a reference it already holds instead of opening a second transaction.
    /// </summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="reference">The transaction reference, which is the host order number.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="payerEmail">The email address Paystack records as the customer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created transaction and its checkout address.</returns>
    Task<PaystackCheckout> InitializeAsync(
        PaymentInstruction instruction,
        string reference,
        PaystackCurrency currency,
        string payerEmail,
        CancellationToken ct);

    /// <summary>
    /// Reads a transaction by its reference.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction.</returns>
    Task<PaystackTransaction> VerifyAsync(string reference, CancellationToken ct);

    /// <summary>
    /// Lists the refunds of a transaction, in the order Paystack gives them.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refunds; empty when the transaction was never refunded.</returns>
    Task<IReadOnlyList<PaystackRefund>> ListRefundsAsync(string reference, CancellationToken ct);

    /// <summary>
    /// Refunds part of a transaction.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="merchantNote">The note to record on the refund, which carries the host refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund Paystack created.</returns>
    Task<PaystackRefund> CreateRefundAsync(
        string reference, long amountMinor, string merchantNote, CancellationToken ct);
}
