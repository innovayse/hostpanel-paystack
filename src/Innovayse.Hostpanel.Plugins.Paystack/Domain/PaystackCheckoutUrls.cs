using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Checks the checkout address Paystack returns before the payer is sent to it: it must be an <c>https</c> address on a
/// Paystack host, so a changed or hostile answer can never send a payer somewhere else.
/// </summary>
internal static class PaystackCheckoutUrls
{
    /// <summary>
    /// The registrable domain of Paystack; the checkout lives on it or on a subdomain of it.
    /// </summary>
    public const string RegistrableDomain = "paystack.com";

    /// <summary>
    /// Tells whether an address is an <c>https</c> address on Paystack's own domain.
    /// </summary>
    /// <param name="url">The address to check; may be <see langword="null"/>, which is never a checkout.</param>
    /// <returns>
    /// <see langword="true"/> when the address is absolute, <c>https</c>, on the default port, carries no credentials
    /// and names <see cref="RegistrableDomain"/> or a subdomain of it.
    /// </returns>
    public static bool IsPaystack([NotNullWhen(true)] string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        return string.Equals(uri.IdnHost, RegistrableDomain, StringComparison.OrdinalIgnoreCase)
            || uri.IdnHost.EndsWith("." + RegistrableDomain, StringComparison.OrdinalIgnoreCase);
    }
}
