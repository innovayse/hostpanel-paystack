using System.Text.Json.Serialization;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

/// <summary>
/// The body of a failed call. Only the short error code is read, and only when it is a short word of safe characters;
/// the message is never taken, because it may repeat what was sent.
/// </summary>
/// <param name="Code">Paystack's short error code, for example <c>duplicate_reference</c>.</param>
internal sealed record PaystackErrorWire([property: JsonPropertyName("code")] string? Code)
{
    /// <summary>
    /// The longest error code that is reported.
    /// </summary>
    public const int MaxCodeLength = 64;

    /// <summary>
    /// Gets the error code only when it is a short word of ASCII letters, digits, underscores, hyphens and dots, which
    /// is what Paystack sends; anything longer or stranger could repeat what was sent and never enters a message or a
    /// log.
    /// </summary>
    /// <returns>The error code, or <see langword="null"/> when it is missing or not of that shape.</returns>
    public string? Bounded()
    {
        var shaped = Code is { Length: > 0 and <= MaxCodeLength } code && code.All(IsSafe);
        return shaped ? Code : null;
    }

    /// <summary>
    /// Tells whether a character may appear in a reported error code.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter or digit, an underscore, a hyphen or a dot.</returns>
    private static bool IsSafe(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.';
    }
}
