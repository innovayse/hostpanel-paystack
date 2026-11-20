using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Dtos;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to Paystack from typed wire records, so no member name is written twice.
/// The amounts are the host minor units, which are Paystack's lowest units, so they go out unchanged.
/// </summary>
internal static class PaystackRequests
{
    /// <summary>
    /// The label of the order number field in the Paystack dashboard.
    /// </summary>
    private const string OrderNumberLabel = "Order number";

    /// <summary>
    /// The machine name of the order number field.
    /// </summary>
    private const string OrderNumberVariable = "order_number";

    /// <summary>
    /// The label of the description field in the Paystack dashboard.
    /// </summary>
    private const string DescriptionLabel = "Description";

    /// <summary>
    /// The machine name of the description field.
    /// </summary>
    private const string DescriptionVariable = "description";

    /// <summary>
    /// The longest description sent, in characters. It is this plugin's own cap, not a documented Paystack limit: the
    /// description is free text from the host and a custom field is only a label for the dashboard.
    /// </summary>
    private const int MaxDescriptionLength = 255;

    /// <summary>
    /// Builds the initialize body: the customer email, the amount in minor units and the currency, the reference that
    /// is the host order number, the address the payer returns to, and the order number and description as custom
    /// fields, so the payment can be matched with its invoice in the Paystack dashboard.
    /// </summary>
    /// <param name="instruction">The host payment instruction.</param>
    /// <param name="reference">The transaction reference, which is the host order number.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="payerEmail">The email address Paystack records as the customer.</param>
    /// <returns>The JSON body.</returns>
    public static string Initialize(
        PaymentInstruction instruction, string reference, PaystackCurrency currency, string payerEmail)
    {
        var fields = new List<PaystackCustomFieldWire>
        {
            new(OrderNumberLabel, OrderNumberVariable, instruction.OrderNumber),
        };
        if (!string.IsNullOrWhiteSpace(instruction.Description))
        {
            var description = instruction.Description.Trim();
            fields.Add(new PaystackCustomFieldWire(
                DescriptionLabel,
                DescriptionVariable,
                PaystackTexts.Truncate(description, MaxDescriptionLength)));
        }

        var body = new PaystackInitializeBodyWire(
            payerEmail,
            instruction.AmountMinor,
            currency.Alpha,
            reference,
            instruction.ReturnUrl,
            new PaystackMetadataWire(fields));
        return JsonSerializer.Serialize(body);
    }

    /// <summary>
    /// Builds the body of a partial refund of a transaction.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference.</param>
    /// <param name="amountMinor">The amount to refund, in minor units.</param>
    /// <param name="merchantNote">The note to record on the refund, which carries the host refund id.</param>
    /// <returns>The JSON body.</returns>
    public static string Refund(string reference, long amountMinor, string merchantNote)
    {
        return JsonSerializer.Serialize(new PaystackRefundBodyWire(reference, amountMinor, merchantNote));
    }
}
