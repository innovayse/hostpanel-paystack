using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;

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
    /// The start of the reference of a charge of a stored method.
    /// </summary>
    private const string StoredChargePrefix = "hp-sc-";

    /// <summary>
    /// The longest idempotency key the host creates, in characters.
    /// </summary>
    public const int MaxIdempotencyKeyLength = 64;

    /// <summary>
    /// How many hexadecimal digits of the digest of the key the reference keeps: 160 bits, far beyond any collision.
    /// </summary>
    private const int StoredChargeDigestLength = 40;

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
    /// Builds the reference of a charge of a stored method from the idempotency key of the host. The key is created
    /// once per attempt, so the same attempt always meets the same transaction and a new attempt never does. The key is
    /// opaque and may hold characters a Paystack reference may not, so the reference is a fixed length prefix of the
    /// SHA-256 of the key in lower case hexadecimal, behind a prefix that keeps it apart from the reference of a payment.
    /// </summary>
    /// <param name="idempotencyKey">The host key: opaque ASCII, at most <see cref="MaxIdempotencyKeyLength"/> characters.</param>
    /// <returns>The reference, which is also a valid payment reference of this plugin.</returns>
    /// <exception cref="ArgumentException">The key is empty or longer than the host allows.</exception>
    public static string ForStoredCharge(string idempotencyKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(idempotencyKey);
        if (idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            throw new ArgumentException(
                $"The idempotency key must be at most {MaxIdempotencyKeyLength} characters.", nameof(idempotencyKey));
        }

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(idempotencyKey))).ToLowerInvariant();
        return StoredChargePrefix + digest[..StoredChargeDigestLength];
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
