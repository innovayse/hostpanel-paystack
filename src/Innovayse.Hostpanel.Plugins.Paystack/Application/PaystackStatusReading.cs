using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application;

/// <summary>
/// A transaction read from Paystack: the status the host gets, and whether a successful answer had to be kept pending.
/// </summary>
/// <param name="Status">The status handed to the host.</param>
/// <param name="PaidAnswerUnusable">
/// <see langword="true"/> when Paystack calls the payment successful but the answer is not the one asked for or carries
/// no usable amount or currency, so it was not trusted and the status is pending.
/// </param>
internal sealed record PaystackStatusReading(GatewayPaymentStatus Status, bool PaidAnswerUnusable = false);
