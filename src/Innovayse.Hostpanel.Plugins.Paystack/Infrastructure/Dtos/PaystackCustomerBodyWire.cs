using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of the call that creates a customer.
/// </summary>
/// <param name="Email">The customer's email address.</param>
/// <param name="FirstName">The name to record, or <see langword="null"/> to record none.</param>
internal sealed record PaystackCustomerBodyWire(
    [property: JsonPropertyName("email")] string Email,
    [property: JsonPropertyName("first_name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FirstName);
