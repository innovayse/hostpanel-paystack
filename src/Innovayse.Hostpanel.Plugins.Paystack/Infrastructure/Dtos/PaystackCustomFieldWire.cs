using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// One custom field of the metadata of a transaction, which the Paystack dashboard shows beside the payment.
/// </summary>
/// <param name="DisplayName">The label the dashboard shows.</param>
/// <param name="VariableName">The machine name of the field.</param>
/// <param name="Value">The value the dashboard shows.</param>
internal sealed record PaystackCustomFieldWire(
    [property: JsonPropertyName("display_name")] string DisplayName,
    [property: JsonPropertyName("variable_name")] string VariableName,
    [property: JsonPropertyName("value")] string Value);
