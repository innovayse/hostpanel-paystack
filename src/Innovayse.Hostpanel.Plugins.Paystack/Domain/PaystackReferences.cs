using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Builds the reference of a payment. The host makes the order number unique per attempt, so the order number itself is
/// the Paystack reference. A duplicate reference can therefore only appear for a repeat within the same second, and it
/// meets Paystack's refusal of a reference it already holds instead of opening a second transaction. The reference is
/// what the host later asks about.
/// </summary>
internal static class PaystackReferences
{
    /// <summary>
    /// The longest order number accepted; a conservative limit, because Paystack documents none.
    /// </summary>
    public const int MaxLength = 64;

    /// <summary>
    /// Checks an order number against what Paystack allows in a reference and returns it as the reference.
    /// </summary>
    /// <param name="orderNumber">
    /// The host order number: ASCII letters and digits, hyphens, dots and equal signs, the characters Paystack allows.
    /// </param>
    /// <returns>The reference, which is the order number unchanged.</returns>
    /// <exception cref="ArgumentException">
    /// The order number is empty, longer than <see cref="MaxLength"/> or holds another character.
    /// </exception>
    public static string ForPayment(string orderNumber)
    {
        ArgumentException.ThrowIfNullOrEmpty(orderNumber);
        if (!IsValid(orderNumber))
        {
            throw new ArgumentException(
                "The order number must hold only letters, digits, hyphens, dots and equal signs, "
                + $"at most {MaxLength} characters.",
                nameof(orderNumber));
        }

        return orderNumber;
    }

    /// <summary>
    /// Tells whether a text is a reference this plugin could have made: not empty, at most <see cref="MaxLength"/>
    /// characters, and only the characters Paystack allows.
    /// </summary>
    /// <param name="reference">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text passes <see cref="ForPayment"/>.</returns>
    public static bool IsValid([NotNullWhen(true)] string? reference)
    {
        return !string.IsNullOrEmpty(reference) && reference.Length <= MaxLength && reference.All(IsAllowed);
    }

    /// <summary>
    /// Tells whether a character may appear in a reference.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for an ASCII letter or digit, a hyphen, a dot or an equal sign.</returns>
    private static bool IsAllowed(char character)
    {
        return char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '=';
    }
}
