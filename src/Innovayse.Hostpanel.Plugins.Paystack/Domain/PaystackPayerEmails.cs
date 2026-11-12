using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Checks the email address sent to Paystack as the customer of a payment. Paystack requires one: it is the payer's
/// address from the host, or the one the merchant configures when the host knows none.
/// </summary>
internal static class PaystackPayerEmails
{
    /// <summary>
    /// Tells whether a text is a plain email address with nothing around it.
    /// </summary>
    /// <param name="email">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the text is exactly one address, with no display name.</returns>
    public static bool IsValid([NotNullWhen(true)] string? email)
    {
        return MailAddress.TryCreate(email, out var address)
            && string.Equals(address.Address, email, StringComparison.Ordinal);
    }
}
