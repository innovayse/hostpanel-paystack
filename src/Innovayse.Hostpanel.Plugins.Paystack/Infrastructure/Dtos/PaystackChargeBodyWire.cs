using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of the call that charges an authorization the payer made earlier.
/// </summary>
/// <param name="Email">The email address of the customer the authorization belongs to.</param>
/// <param name="Amount">The amount in the lowest unit of the currency, sent as a JSON number.</param>
/// <param name="AuthorizationCode">The authorization to charge.</param>
/// <param name="Reference">The transaction reference, made from the host idempotency key.</param>
/// <param name="Currency">The alphabetic currency code.</param>
/// <param name="SplitCode">The transaction split, or <see langword="null"/> for none.</param>
/// <param name="Subaccount">The subaccount, or <see langword="null"/> for none.</param>
internal sealed record PaystackChargeBodyWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("amount")] long Amount,
    [property: JsonPropertyName("authorization_code")] string AuthorizationCode,
    [property: JsonPropertyName("reference")] string Reference,
    [property: JsonPropertyName("currency")] string Currency,
    [property: JsonPropertyName("split_code"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SplitCode,
    [property: JsonPropertyName("subaccount"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Subaccount);
