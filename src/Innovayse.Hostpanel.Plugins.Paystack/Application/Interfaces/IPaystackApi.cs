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
    /// <param name="options">The channels, the split and the customer to keep the payment method for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The created transaction and its checkout address.</returns>
    Task<PaystackCheckout> InitializeAsync(
        PaymentInstruction instruction,
        string reference,
        PaystackCurrency currency,
        string payerEmail,
        PaystackCheckoutOptions options,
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
    /// Reads one refund by its id.
    /// </summary>
    /// <param name="refundId">The Paystack refund id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The refund.</returns>
    Task<PaystackRefund> FetchRefundAsync(string refundId, CancellationToken ct);

    /// <summary>
    /// Reads a transaction by its reference, when Paystack knows it.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction, or <see langword="null"/> when Paystack does not know the reference.</returns>
    Task<PaystackTransaction?> FindTransactionAsync(string reference, CancellationToken ct);

    /// <summary>
    /// Reads a customer with its authorizations, when Paystack knows it.
    /// </summary>
    /// <param name="codeOrEmail">The customer code, or the email address the customer was created with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer, or <see langword="null"/> when Paystack does not know it.</returns>
    Task<PaystackCustomer?> FindCustomerAsync(string codeOrEmail, CancellationToken ct);

    /// <summary>
    /// Creates a customer.
    /// </summary>
    /// <param name="email">The customer's email address.</param>
    /// <param name="name">The name to record, or <see langword="null"/> for none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer.</returns>
    Task<PaystackCustomer> CreateCustomerAsync(string email, string? name, CancellationToken ct);

    /// <summary>
    /// Charges an authorization the payer made earlier, without the payer.
    /// </summary>
    /// <param name="email">The email address of the customer the authorization belongs to.</param>
    /// <param name="amountMinor">The amount to charge, in minor units.</param>
    /// <param name="authorizationCode">The authorization to charge.</param>
    /// <param name="reference">The transaction reference, made from the host idempotency key.</param>
    /// <param name="currency">The currency to charge in.</param>
    /// <param name="split">How the payment is shared.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The transaction as Paystack answers it, or <see langword="null"/> when Paystack refused the request itself (HTTP
    /// 400), which is final; any other failure is raised because the outcome is then unknown.
    /// </returns>
    Task<PaystackTransaction?> ChargeAuthorizationAsync(
        string email,
        long amountMinor,
        string authorizationCode,
        string reference,
        PaystackCurrency currency,
        PaystackSplit split,
        CancellationToken ct);

    /// <summary>
    /// Deactivates an authorization, so it can no longer be charged.
    /// </summary>
    /// <param name="authorizationCode">The authorization to deactivate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when Paystack has deactivated it.</returns>
    Task DeactivateAuthorizationAsync(string authorizationCode, CancellationToken ct);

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
