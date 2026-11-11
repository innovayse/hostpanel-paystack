using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The envelope every successful Paystack answer is wrapped in.
/// </summary>
/// <typeparam name="T">The wire shape of the <c>data</c> member.</typeparam>
/// <param name="Status">
/// <see langword="true"/> when Paystack says the call worked; anything else is not a success.
/// </param>
/// <param name="Data">The resource, or the list of resources.</param>
/// <param name="Meta">The paging of a list answer.</param>
internal sealed record PaystackEnvelopeWire<T>(
    [property: JsonPropertyName("status")] bool? Status,
    [property: JsonPropertyName("data")] T? Data,
    [property: JsonPropertyName("meta")] PaystackMetaWire? Meta = null);
