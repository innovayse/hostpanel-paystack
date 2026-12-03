using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of the call that deactivates an authorization.
/// </summary>
/// <param name="AuthorizationCode">The authorization to deactivate.</param>
internal sealed record PaystackDeactivateBodyWire(
    [property: JsonPropertyName("authorization_code")] string AuthorizationCode);
