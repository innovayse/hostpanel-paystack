using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// A refund as the plugin understands it, free of any wire format.
/// </summary>
/// <param name="Id">The refund id as text; the reference this plugin hands back to the host.</param>
/// <param name="Status">The status as the plugin reads Paystack's word, never the word itself.</param>
/// <param name="MerchantNote">
/// The note recorded on the refund, which carries the host refund id for a refund this plugin made.
/// </param>
/// <param name="TransactionReference">
/// The reference of the transaction the refund belongs to, when Paystack stated it.
/// </param>
internal sealed record PaystackRefund(
    string? Id, PaystackRefundStatus Status, string? MerchantNote, string? TransactionReference = null);
