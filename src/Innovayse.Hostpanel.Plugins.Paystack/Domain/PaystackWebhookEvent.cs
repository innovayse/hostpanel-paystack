using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// A webhook delivery as the plugin understands it: what it announces and which transaction it names. It is a hint,
/// never proof, so it carries nothing else.
/// </summary>
/// <param name="Kind">What the delivery announces.</param>
/// <param name="Reference">The reference of the transaction the delivery names, when it names one.</param>
internal sealed record PaystackWebhookEvent(PaystackWebhookEventKind Kind, string? Reference)
{
    /// <summary>
    /// The name of the event that announces a successful charge.
    /// </summary>
    private const string ChargeSuccessName = "charge.success";

    /// <summary>
    /// The start of the name of every refund event.
    /// </summary>
    private const string RefundEventPrefix = "refund.";

    /// <summary>
    /// Reads a delivery body.
    /// </summary>
    /// <param name="body">The raw body of a delivery whose signature was already checked.</param>
    /// <returns>The event, or <see langword="null"/> when the body is not a JSON object.</returns>
    public static PaystackWebhookEvent? Read(ReadOnlyMemory<byte> body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var name = TextOf(root, "event");
            var kind = name switch
            {
                ChargeSuccessName => PaystackWebhookEventKind.ChargeSuccess,
                not null when name.StartsWith(RefundEventPrefix, StringComparison.Ordinal)
                    => PaystackWebhookEventKind.RefundChanged,
                _ => PaystackWebhookEventKind.Other,
            };

            // A charge names its transaction as the reference; a refund names the transaction it belongs to.
            var member = kind == PaystackWebhookEventKind.RefundChanged ? "transaction_reference" : "reference";
            var reference = root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
                ? TextOf(data, member)
                : null;
            return new PaystackWebhookEvent(kind, reference);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads a member as text.
    /// </summary>
    /// <param name="element">The JSON object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing or not a string.</returns>
    private static string? TextOf(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var member) && member.ValueKind == JsonValueKind.String
            ? member.GetString()
            : null;
    }
}
