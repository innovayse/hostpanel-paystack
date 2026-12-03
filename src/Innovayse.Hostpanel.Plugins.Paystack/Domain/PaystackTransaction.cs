using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// A transaction as the plugin understands it, free of any wire format.
/// </summary>
/// <param name="Reference">The Paystack transaction reference; the gateway order id of this plugin.</param>
/// <param name="Status">The status as the plugin reads Paystack's word, never the word itself.</param>
/// <param name="Currency">The alphabetic ISO 4217 currency code of the transaction, when Paystack stated it.</param>
/// <param name="Amount">The amount in the lowest unit of the currency, as Paystack stated it, when it did.</param>
/// <param name="Authorization">The authorization the payment made, when Paystack stated one.</param>
/// <param name="CustomerCode">The code of the customer Paystack recorded for the payment, when it stated one.</param>
/// <param name="SaveForCustomer">
/// The customer code this plugin wrote into the metadata of the transaction to say that the payer asked to keep the
/// method, or <see langword="null"/> when the payer did not.
/// </param>
internal sealed record PaystackTransaction(
    string? Reference,
    PaystackTransactionStatus Status,
    string? Currency,
    decimal? Amount,
    PaystackAuthorization? Authorization = null,
    string? CustomerCode = null,
    string? SaveForCustomer = null)
{
    /// <summary>
    /// Tells whether this answer is for the transaction that was asked about. Every use of an answer checks it first,
    /// so an answer for another transaction is never paid or refunded in the name of the one asked for.
    /// </summary>
    /// <param name="requestedReference">The transaction reference the host asked about.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that reference.</returns>
    public bool IsFor(string requestedReference)
    {
        return string.Equals(Reference, requestedReference, StringComparison.Ordinal);
    }
}
