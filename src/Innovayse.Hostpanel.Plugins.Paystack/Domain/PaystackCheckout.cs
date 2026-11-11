namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// The answer to starting a payment: the transaction that was created and the page the payer pays on.
/// </summary>
/// <param name="Reference">The reference of the created transaction; the gateway order id of this plugin.</param>
/// <param name="AuthorizationUrl">
/// The hosted checkout address, or <see langword="null"/> when Paystack named none.
/// </param>
internal sealed record PaystackCheckout(string? Reference, string? AuthorizationUrl);
