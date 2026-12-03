using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The metadata of a transaction, sent so a payment can be matched with its order in the Paystack dashboard.
/// </summary>
/// <param name="CustomFields">The fields the dashboard shows beside the payment.</param>
/// <param name="SaveForCustomer">
/// The customer code the payer asked to keep the payment method for, or <see langword="null"/> when the payer did not.
/// Paystack hands it back unchanged, which is how a later status read knows the method is to be kept.
/// </param>
internal sealed record PaystackMetadataWire(
    [property: JsonPropertyName("custom_fields")] IReadOnlyList<PaystackCustomFieldWire> CustomFields,
    [property: JsonPropertyName(PaystackMetadataWire.SaveForCustomerKey), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SaveForCustomer = null)
{
    /// <summary>
    /// The metadata member that carries <see cref="SaveForCustomer"/>.
    /// </summary>
    public const string SaveForCustomerKey = "hostpanel_save_for";
}
