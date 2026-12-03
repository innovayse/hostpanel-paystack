using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// An authorization as Paystack returns it, in a transaction and in a customer.
/// </summary>
/// <param name="AuthorizationCode">The authorization code.</param>
/// <param name="Reusable">Whether Paystack allows it to be charged again.</param>
/// <param name="Channel">The channel word, for example <c>card</c>.</param>
/// <param name="Brand">The card network or bank.</param>
/// <param name="Last4">The last four digits.</param>
/// <param name="ExpMonth">The expiry month, a number that Paystack writes as text.</param>
/// <param name="ExpYear">The expiry year, a number that Paystack writes as text.</param>
internal sealed record PaystackAuthorizationWire(
    [property: JsonPropertyName("authorization_code")] string? AuthorizationCode,
    [property: JsonPropertyName("reusable")] bool? Reusable,
    [property: JsonPropertyName("channel")] string? Channel,
    [property: JsonPropertyName("brand")] string? Brand,
    [property: JsonPropertyName("last4")] string? Last4,
    [property: JsonPropertyName("exp_month"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] int? ExpMonth,
    [property: JsonPropertyName("exp_year"), JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] int? ExpYear)
{
    /// <summary>
    /// Converts the wire authorization into the plugin's own, reading the channel word once and exactly. A missing
    /// <c>reusable</c> is not reusable.
    /// </summary>
    /// <returns>The authorization.</returns>
    public PaystackAuthorization ToDomain()
    {
        return new PaystackAuthorization(
            AuthorizationCode,
            Reusable == true,
            PaystackChannels.FromWord(Channel),
            Brand,
            Last4,
            ExpMonth ?? 0,
            ExpYear ?? 0);
    }
}
