namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// A customer as Paystack keeps it: the code the host stores per client, the email Paystack charges on behalf of, and
/// the authorizations the customer has made.
/// </summary>
/// <param name="Code">The customer code, for example <c>CUS_xxx</c>.</param>
/// <param name="Email">The customer's email address, or <see langword="null"/> when Paystack stated none.</param>
/// <param name="Authorizations">The authorizations of the customer; empty when there are none.</param>
internal sealed record PaystackCustomer(
    string? Code, string? Email, IReadOnlyList<PaystackAuthorization> Authorizations)
{
    /// <summary>
    /// Tells whether this answer is for the customer that was asked about, so an answer for another customer is never
    /// charged or listed in the name of the one asked for.
    /// </summary>
    /// <param name="requestedCode">The customer code asked for.</param>
    /// <returns><see langword="true"/> when the answer carries exactly that code.</returns>
    public bool IsFor(string requestedCode)
    {
        return string.Equals(Code, requestedCode, StringComparison.Ordinal);
    }
}
