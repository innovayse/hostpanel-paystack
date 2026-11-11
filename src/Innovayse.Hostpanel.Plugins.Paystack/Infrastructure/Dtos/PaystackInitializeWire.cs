using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The <c>data</c> of the answer to creating a transaction.
/// </summary>
/// <param name="AuthorizationUrl">The hosted checkout address.</param>
/// <param name="Reference">The transaction reference.</param>
internal sealed record PaystackInitializeWire(
    [property: JsonPropertyName("authorization_url")] string? AuthorizationUrl,
    [property: JsonPropertyName("reference")] string? Reference)
{
    /// <summary>
    /// Converts the wire answer into the plugin's own checkout.
    /// </summary>
    /// <returns>The checkout.</returns>
    public PaystackCheckout ToDomain()
    {
        return new PaystackCheckout(Reference, AuthorizationUrl);
    }
}
