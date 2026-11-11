namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// One currency Paystack settles in.
/// </summary>
/// <param name="Alpha">The alphabetic ISO 4217 code Paystack uses, for example <c>NGN</c>.</param>
/// <param name="Numeric">The ISO 4217 numeric code the host uses, for example <c>566</c>.</param>
internal sealed record PaystackCurrency(string Alpha, string Numeric);
