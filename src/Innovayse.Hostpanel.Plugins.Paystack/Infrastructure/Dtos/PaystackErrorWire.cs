using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of a failed call. Only the short error code is read; the message is never taken, because it may repeat what
/// was sent.
/// </summary>
/// <param name="Code">Paystack's short error code.</param>
internal sealed record PaystackErrorWire([property: JsonPropertyName("code")] string? Code);
