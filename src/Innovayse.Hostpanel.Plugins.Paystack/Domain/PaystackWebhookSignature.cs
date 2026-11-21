using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Checks the <c>x-paystack-signature</c> of a webhook: the lower case hexadecimal HMAC SHA-512 of the raw request
/// body, made with the account's secret key. The comparison takes the same time whatever the two texts share.
/// </summary>
internal static class PaystackWebhookSignature
{
    /// <summary>
    /// The name of the header that carries the signature.
    /// </summary>
    public const string HeaderName = "x-paystack-signature";

    /// <summary>
    /// The length of a hexadecimal SHA-512 digest.
    /// </summary>
    public const int HexLength = 128;

    /// <summary>
    /// Computes the signature Paystack sends for a body.
    /// </summary>
    /// <param name="body">The raw request body, byte for byte as it arrived.</param>
    /// <param name="secretKey">The secret key; never written to a log or a message.</param>
    /// <returns>The 128 character lower case hexadecimal digest.</returns>
    public static string Compute(ReadOnlySpan<byte> body, string secretKey)
    {
        var digest = HMACSHA512.HashData(Encoding.UTF8.GetBytes(secretKey), body);
        return Convert.ToHexString(digest).ToLowerInvariant();
    }

    /// <summary>
    /// Tells whether a signature is the one a body and a key give. The signature must be exactly 128 lower case
    /// hexadecimal characters; anything else, including the same digest in upper case, is not accepted.
    /// </summary>
    /// <param name="body">The raw request body, byte for byte as it arrived.</param>
    /// <param name="signature">The header value; may be <see langword="null"/> when the header is missing.</param>
    /// <param name="secretKey">The secret key; never written to a log or a message.</param>
    /// <returns><see langword="true"/> when the signature matches.</returns>
    public static bool IsValid(ReadOnlySpan<byte> body, string? signature, string secretKey)
    {
        if (signature is not { Length: HexLength })
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Compute(body, secretKey));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(signature));
    }
}
