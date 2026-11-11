using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of the call that creates a refund.
/// </summary>
/// <param name="Transaction">The reference of the transaction to refund.</param>
/// <param name="Amount">The amount to refund in the lowest unit of the currency, sent as a JSON number.</param>
/// <param name="MerchantNote">The note recorded on the refund, which carries the host refund id.</param>
internal sealed record PaystackRefundBodyWire(
    [property: JsonPropertyName("transaction")] string Transaction,
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("merchant_note")] string MerchantNote);
