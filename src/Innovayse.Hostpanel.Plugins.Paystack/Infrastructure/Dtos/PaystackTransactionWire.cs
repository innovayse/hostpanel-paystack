using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// A transaction as the verify and the charge calls return it.
/// </summary>
/// <param name="Reference">The transaction reference.</param>
/// <param name="Status">The status word, for example <c>success</c>.</param>
/// <param name="Amount">The amount in the lowest unit of the currency.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="Authorization">The authorization the payment made.</param>
/// <param name="Customer">The customer Paystack recorded for the payment.</param>
/// <param name="Metadata">
/// The metadata sent with the transaction, which Paystack answers as an object or as the text of one.
/// </param>
internal sealed record PaystackTransactionWire(
    [property: JsonPropertyName("reference")] string? Reference,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("amount")] decimal? Amount,
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("authorization")] PaystackAuthorizationWire? Authorization = null,
    [property: JsonPropertyName("customer")] PaystackCustomerCodeWire? Customer = null,
    [property: JsonPropertyName("metadata")] JsonElement? Metadata = null)
{
    /// <summary>
    /// Converts the wire transaction into the plugin's own transaction, reading the status word once and exactly.
    /// </summary>
    /// <returns>The transaction.</returns>
    public PaystackTransaction ToDomain()
    {
        return new PaystackTransaction(
            Reference,
            PaystackStatusWords.ToTransactionStatus(Status),
            Currency,
            Amount,
            Authorization?.ToDomain(),
            Customer?.CustomerCode,
            SaveForCustomerOf(Metadata));
    }

    /// <summary>
    /// Reads the customer code this plugin wrote into the metadata, if it is there.
    /// </summary>
    /// <param name="metadata">The metadata as Paystack answered it.</param>
    /// <returns>The customer code, or <see langword="null"/> when the metadata does not carry one.</returns>
    private static string? SaveForCustomerOf(JsonElement? metadata)
    {
        if (metadata is not { } element)
        {
            return null;
        }

        try
        {
            // Paystack sometimes answers the metadata as the text of a JSON object instead of the object itself.
            using var parsed = element.ValueKind == JsonValueKind.String
                ? JsonDocument.Parse(element.GetString() ?? "null")
                : null;
            var root = parsed?.RootElement ?? element;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty(PaystackMetadataWire.SaveForCustomerKey, out var code)
                && code.ValueKind == JsonValueKind.String
                    ? code.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
