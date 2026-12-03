using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// What the operator's settings and the payer's choice add to a new transaction beyond the amount: which channels to
/// offer, how to share the payment, and whether the payer asked to keep the payment method.
/// </summary>
/// <param name="Channels">The channels to offer; empty to offer every channel enabled on the account.</param>
/// <param name="Split">How the payment is shared.</param>
/// <param name="SaveForCustomer">
/// The customer code to keep the payment method for, or <see langword="null"/> when the payer did not ask.
/// </param>
internal sealed record PaystackCheckoutOptions(
    IReadOnlyList<PaystackChannel> Channels, PaystackSplit Split, string? SaveForCustomer);
