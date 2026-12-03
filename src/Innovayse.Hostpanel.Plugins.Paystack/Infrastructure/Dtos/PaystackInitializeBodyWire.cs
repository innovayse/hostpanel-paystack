using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of the call that creates a transaction.
/// </summary>
/// <param name="Email">The customer email address Paystack records.</param>
/// <param name="Amount">The amount in the lowest unit of the currency, sent as a JSON number.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="Reference">The transaction reference, which is the host order number.</param>
/// <param name="CallbackUrl">The address the payer returns to after the checkout.</param>
/// <param name="Metadata">The order details the dashboard shows beside the payment.</param>
/// <param name="Channels">The channels to offer, or <see langword="null"/> to offer every enabled one.</param>
/// <param name="SplitCode">The transaction split, or <see langword="null"/> for none.</param>
/// <param name="Subaccount">The subaccount, or <see langword="null"/> for none.</param>
internal sealed record PaystackInitializeBodyWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("reference")] string Reference,
    [property: JsonPropertyName("callback_url")] string CallbackUrl,
    [property: JsonPropertyName("metadata")] PaystackMetadataWire Metadata,
    [property: JsonPropertyName("channels"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Channels,
    [property: JsonPropertyName("split_code"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SplitCode,
    [property: JsonPropertyName("subaccount"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Subaccount);
