using System.Globalization;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// A refund as Paystack returns it, from the create call and from the list.
/// </summary>
/// <param name="Id">The refund id, a number that is also read when it is written as text.</param>
/// <param name="Status">The status word, for example <c>pending</c>.</param>
/// <param name="MerchantNote">The note recorded on the refund.</param>
internal sealed record PaystackRefundWire(
    [property: JsonPropertyName("id"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long? Id,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("merchant_note")] string? MerchantNote)
{
    /// <summary>
    /// Converts the wire refund into the plugin's own refund, reading the status word once and exactly.
    /// </summary>
    /// <returns>The refund.</returns>
    public PaystackRefund ToDomain()
    {
        return new PaystackRefund(
            Id?.ToString(CultureInfo.InvariantCulture), PaystackStatusWords.ToRefundStatus(Status), MerchantNote);
    }
}
