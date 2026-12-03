namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// How Paystack shares a payment with another party, as the operator configured it: a transaction split or a
/// subaccount, never both. A payment with neither goes entirely to the merchant.
/// </summary>
/// <param name="SplitCode">The code of a transaction split, for example <c>SPL_xxx</c>, or <see langword="null"/>.</param>
/// <param name="Subaccount">The code of a subaccount, for example <c>ACCT_xxx</c>, or <see langword="null"/>.</param>
internal sealed record PaystackSplit(string? SplitCode, string? Subaccount)
{
    /// <summary>
    /// Gets the split of a payment that is not shared.
    /// </summary>
    public static PaystackSplit None { get; } = new(null, null);

    /// <summary>
    /// Reads the two settings.
    /// </summary>
    /// <param name="splitCode">The <c>split_code</c> setting; <see langword="null"/> or empty for none.</param>
    /// <param name="subaccount">The <c>subaccount</c> setting; <see langword="null"/> or empty for none.</param>
    /// <returns>The split.</returns>
    /// <exception cref="FormatException">
    /// Both are set, or one is not a code of its kind: a payment is never sent to an account the operator did not name.
    /// </exception>
    public static PaystackSplit Read(string? splitCode, string? subaccount)
    {
        var split = Clean(splitCode);
        var account = Clean(subaccount);
        if (split is not null && account is not null)
        {
            throw new FormatException("Set either a split code or a subaccount, not both.");
        }

        if (split is not null && !PaystackIdentifiers.IsSplitCode(split))
        {
            throw new FormatException("The split code is not a Paystack split code.");
        }

        if (account is not null && !PaystackIdentifiers.IsSubaccountCode(account))
        {
            throw new FormatException("The subaccount is not a Paystack subaccount code.");
        }

        return split is null && account is null ? None : new PaystackSplit(split, account);
    }

    /// <summary>
    /// Trims a setting and turns an empty one into <see langword="null"/>.
    /// </summary>
    /// <param name="value">The setting.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when there is none.</returns>
    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
