using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// A transaction as the verify call returns it.
/// </summary>
/// <param name="Reference">The transaction reference.</param>
/// <param name="Status">The status word, for example <c>success</c>.</param>
/// <param name="Amount">The amount in the lowest unit of the currency.</param>
/// <param name="Currency">The alphabetic currency code.</param>
internal sealed record PaystackTransactionWire(
    [property: JsonPropertyName("reference")] string? Reference,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("amount")] decimal? Amount,
    [property: JsonPropertyName("currency")] string? Currency)
{
    /// <summary>
    /// Converts the wire transaction into the plugin's own transaction, reading the status word once and exactly.
    /// </summary>
    /// <returns>The transaction.</returns>
    public PaystackTransaction ToDomain()
    {
        return new PaystackTransaction(Reference, PaystackStatusWords.ToTransactionStatus(Status), Currency, Amount);
    }
}
