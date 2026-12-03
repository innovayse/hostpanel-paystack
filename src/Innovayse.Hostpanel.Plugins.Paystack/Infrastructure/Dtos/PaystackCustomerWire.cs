using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// A customer as Paystack returns it from the create and the fetch call.
/// </summary>
/// <param name="CustomerCode">The customer code.</param>
/// <param name="Email">The customer's email address.</param>
/// <param name="Authorizations">The authorizations of the customer; only the fetch call lists them.</param>
internal sealed record PaystackCustomerWire(
    [property: JsonPropertyName("customer_code")] string? CustomerCode,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("authorizations")] IReadOnlyList<PaystackAuthorizationWire>? Authorizations)
{
    /// <summary>
    /// Converts the wire customer into the plugin's own.
    /// </summary>
    /// <returns>The customer.</returns>
    public PaystackCustomer ToDomain()
    {
        var authorizations = (Authorizations ?? []).Select(a => a.ToDomain()).ToList();
        return new PaystackCustomer(CustomerCode, Email, authorizations);
    }
}
