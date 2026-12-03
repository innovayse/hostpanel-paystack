using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The customer a transaction names in its answer: only the code is read.
/// </summary>
/// <param name="CustomerCode">The customer code.</param>
internal sealed record PaystackCustomerCodeWire([property: JsonPropertyName("customer_code")] string? CustomerCode);
