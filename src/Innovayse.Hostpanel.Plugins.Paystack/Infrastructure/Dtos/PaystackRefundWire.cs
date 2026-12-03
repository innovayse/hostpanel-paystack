using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// A refund as Paystack returns it, from the create call, from the list and from the fetch call.
/// </summary>
/// <param name="Id">The refund id, a number that is also read when it is written as text.</param>
/// <param name="Status">The status word, for example <c>pending</c>.</param>
/// <param name="MerchantNote">The note recorded on the refund.</param>
/// <param name="Transaction">
/// The transaction the refund belongs to, an object with its <c>reference</c>; kept as written so an answer of
/// another shape reads as no reference instead of failing.
/// </param>
internal sealed record PaystackRefundWire(
    [property: JsonPropertyName("id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("merchant_note")] string? MerchantNote,
    [property: JsonPropertyName("transaction")] JsonElement? Transaction = null)
{
    /// <summary>
    /// Converts the wire refund into the plugin's own refund, reading the status word once and exactly.
    /// </summary>
    /// <returns>The refund.</returns>
    public PaystackRefund ToDomain()
    {
        return new PaystackRefund(
            Id?.ToString(CultureInfo.InvariantCulture),
            PaystackStatusWords.ToRefundStatus(Status),
            MerchantNote,
            TransactionReferenceOf(Transaction));
    }

    /// <summary>
    /// Reads the reference out of the transaction member.
    /// </summary>
    /// <param name="transaction">The member as written; may be missing.</param>
    /// <returns>The reference, or <see langword="null"/> when the member is not an object that holds one.</returns>
    private static string? TransactionReferenceOf(JsonElement? transaction)
    {
        return transaction is { ValueKind: JsonValueKind.Object } element
            && element.TryGetProperty("reference", out var reference)
            && reference.ValueKind == JsonValueKind.String
                ? reference.GetString()
                : null;
    }
}
