using System.Diagnostics.CodeAnalysis;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// Checks the identifiers Paystack hands out, so one that reaches a path, a body or a store is of the shape this plugin
/// expects and nothing else.
/// </summary>
internal static class PaystackIdentifiers
{
    /// <summary>
    /// The prefix of a customer code.
    /// </summary>
    private const string CustomerPrefix = "CUS_";

    /// <summary>
    /// The prefix of an authorization code.
    /// </summary>
    private const string AuthorizationPrefix = "AUTH_";

    /// <summary>
    /// The prefix of the code of a transaction split.
    /// </summary>
    private const string SplitPrefix = "SPL_";

    /// <summary>
    /// The prefix of the code of a subaccount.
    /// </summary>
    private const string SubaccountPrefix = "ACCT_";

    /// <summary>
    /// The longest identifier accepted; a conservative limit, because Paystack documents none.
    /// </summary>
    private const int MaxLength = 64;

    /// <summary>
    /// Tells whether a text is a customer code such as <c>CUS_xxxxxxxxxx</c>.
    /// </summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a well formed customer code.</returns>
    public static bool IsCustomerCode([NotNullWhen(true)] string? value)
    {
        return Has(value, CustomerPrefix);
    }

    /// <summary>
    /// Tells whether a text is an authorization code such as <c>AUTH_xxxxxxxxxx</c>.
    /// </summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a well formed authorization code.</returns>
    public static bool IsAuthorizationCode([NotNullWhen(true)] string? value)
    {
        return Has(value, AuthorizationPrefix);
    }

    /// <summary>
    /// Tells whether a text is a transaction split code such as <c>SPL_xxxxxxxxxx</c>.
    /// </summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a well formed split code.</returns>
    public static bool IsSplitCode([NotNullWhen(true)] string? value)
    {
        return Has(value, SplitPrefix);
    }

    /// <summary>
    /// Tells whether a text is a subaccount code such as <c>ACCT_xxxxxxxxxx</c>.
    /// </summary>
    /// <param name="value">The text; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a well formed subaccount code.</returns>
    public static bool IsSubaccountCode([NotNullWhen(true)] string? value)
    {
        return Has(value, SubaccountPrefix);
    }

    /// <summary>
    /// Tells whether a text is a prefix followed by at least one ASCII letter or digit and nothing else.
    /// </summary>
    /// <param name="value">The text.</param>
    /// <param name="prefix">The prefix of the kind of identifier.</param>
    /// <returns><see langword="true"/> when the text has that shape.</returns>
    private static bool Has(string? value, string prefix)
    {
        return value is not null
            && value.Length > prefix.Length
            && value.Length <= MaxLength
            && value.StartsWith(prefix, StringComparison.Ordinal)
            && value.Skip(prefix.Length).All(char.IsAsciiLetterOrDigit);
    }
}
