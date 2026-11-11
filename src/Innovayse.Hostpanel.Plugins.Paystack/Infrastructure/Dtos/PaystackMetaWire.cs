using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The <c>meta</c> member of a Paystack list answer.
/// </summary>
/// <param name="PageCount">How many pages the whole list has.</param>
internal sealed record PaystackMetaWire([property: JsonPropertyName("pageCount")] int? PageCount);
