using System.Text.Json.Nodes;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;

/// <summary>
/// Builds the JSON bodies this plugin sends to Paystack. The amounts are the host minor units, which are Paystack's
/// lowest units, so they go out unchanged.
/// </summary>
internal static class PaystackRequests
{
    /// <summary>
    /// The label Paystack shows next to the order number in its dashboard.
    /// </summary>
    private const string OrderFieldLabel = "Order";

    /// <summary>
    /// The machine name of the order number custom field.
    /// </summary>
    private const string OrderFieldName = "order_number";

    /// <summary>
    /// Builds the initialize body: the customer email, the amount in minor units and the currency, the address the
    /// payer returns to, and the host order number as a custom field so the payment can be found in the dashboard. No
    /// reference is sent: Paystack makes one and the plugin reads it from the answer.
    /// </summary>
    /// <param name="instruction">The host payment instruction.</param>
    /// <param name="currency">The currency of the amount.</param>
    /// <param name="payerEmail">The email address Paystack records as the customer.</param>
    /// <returns>The JSON body.</returns>
    public static string Initialize(PaymentInstruction instruction, PaystackCurrency currency, string payerEmail)
    {
        var orderField = new JsonObject
        {
            ["display_name"] = OrderFieldLabel,
            ["variable_name"] = OrderFieldName,
            ["value"] = instruction.OrderNumber,
        };
        var body = new JsonObject
        {
            ["email"] = payerEmail,
            ["amount"] = instruction.AmountMinor,
            ["currency"] = currency.Alpha,
            ["callback_url"] = instruction.ReturnUrl,
            ["metadata"] = new JsonObject { ["custom_fields"] = new JsonArray(orderField) },
        };
        return body.ToJsonString();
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
        var body = new JsonObject
        {
            ["transaction"] = reference,
            ["amount"] = amountMinor,
            ["merchant_note"] = merchantNote,
        };
        return body.ToJsonString();
    }
}
