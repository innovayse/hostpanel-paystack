namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// A refund as the plugin understands it, free of any wire format.
/// </summary>
/// <param name="Id">The refund id as text; the reference this plugin hands back to the host.</param>
/// <param name="Status">The status word exactly as Paystack wrote it, for example <c>processed</c>.</param>
/// <param name="MerchantNote">
/// The note recorded on the refund, which carries the host refund id for a refund this plugin made.
/// </param>
internal sealed record PaystackRefund(string? Id, string? Status, string? MerchantNote);
