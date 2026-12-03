namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// What a Paystack webhook delivery announces, as far as this plugin acts on it. Every event name the plugin does not
/// know reads as <see cref="Other"/>, so a new event is acknowledged and ignored.
/// </summary>
internal enum PaystackWebhookEventKind
{
    /// <summary>
    /// An event this plugin does not act on.
    /// </summary>
    Other = 0,

    /// <summary>
    /// A charge succeeded: the transaction named by the delivery probably changed and is worth reading.
    /// </summary>
    ChargeSuccess = 1,

    /// <summary>
    /// A refund of a transaction changed (accepted, processing, processed or failed): the order it belongs to is worth
    /// reading again.
    /// </summary>
    RefundChanged = 2,
}
