using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The metadata of a transaction, sent so a payment can be matched with its order in the Paystack dashboard.
/// </summary>
/// <param name="CustomFields">The fields the dashboard shows beside the payment.</param>
internal sealed record PaystackMetadataWire(
    [property: JsonPropertyName("custom_fields")] IReadOnlyList<PaystackCustomFieldWire> CustomFields);
